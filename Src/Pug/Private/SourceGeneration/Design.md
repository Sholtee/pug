# Source Generator Design

## Purpose and integration

`PugSourceGenerator` is a C# incremental generator that turns assembly-level
`PugTemplateAttribute` declarations and registered `AdditionalFiles` into
template implementations and a public `Pug.Templates` catalog. It uses the
shared composition, parsing, and AST-lowering pipeline. See
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for the lowering contract and
[GeneratedCode.md](GeneratedCode.md) for the emitted C# shape.

The `netstandard2.0` package assembly is also packed under
`analyzers/dotnet/cs`, along with its analyzer dependencies. `Pug.props` is
packed under `buildTransitive` and exposes `MSBuildProjectDirectory` and
`PugInternalVariableNamePrefix` as compiler-visible properties.

## Incremental inputs

`TemplateDeclaration.ReadAll` discovers assembly attributes with
`ForAttributeWithMetadataName`. `Initialize` combines declarations,
`AdditionalTextsProvider` files, and global `AnalyzerConfigOptionsProvider`
values for composition, then lowers each template in a separate incremental step.
The collected declarations and generation results feed one source-output registration.
If there are no declarations, generation stops before validating options.

Declarations use structural record equality over the template path, export name,
data-type fingerprint, diagnostic fingerprint, and source location. The data-type
fingerprint and lowering both use `ITypeSymbolExtensions.GetProperties` to discover
public readable instance properties with the same inheritance and name-precedence
rules.

Data-type shapes, diagnostics, and template files use `Fingerprint.Create`, which
accepts `params IEnumerable<object?>`. It feeds byte sequences directly and other
components as UTF-8 text into SHA-256, with null-byte separators, then encodes the hash
as Base64. File fingerprints combine the source text's checksum and normalized full
path. A missing file uses an empty checksum and its normalized path.

`TemplateGeneration` is a standalone internal record carrying composition and lowering
results. Its custom equality compares the entry path, data-type fingerprint, variable
prefix, and ordered dependency fingerprints. Payloads such as syntax trees and errors
are excluded, allowing unchanged inputs to reuse lowering results. Dependencies are
tracked before opening them so adding a previously missing file invalidates the result.
`IsValid` requires a lowering request, a composed template, and no error; a lowered
implementation is not required. Lowering checks this property, then uses `with`
expressions to attach either an implementation or an error.

`GeneratorOptions` requires an absolute `build_property.MSBuildProjectDirectory`.
It reads `build_property.PugInternalVariableNamePrefix`, falling back to the
runtime default when the property is absent or empty. An invalid project
directory or nonempty invalid prefix produces `PUG004` and stops generation.
The resulting code-generation options are passed to
`LoweringRequestFactory.CreateForSourceGeneration`.

## Declaration and file resolution

Each declaration must provide a nonblank path, a public data type usable as a
closed generic type argument, and a non-keyword C# export identifier other than
`Templates`. Public accessibility is checked through containing and generic
argument types; static, ref-like, unbound generic, `void`, and error types are
rejected. Export names are unique within the compilation.

`TemplateDeclaration.ResolvePath` interprets the attribute path relative to
the declaring C# file, rejects rooted paths, and requires the resolved file to
remain inside the project directory. It returns a project-relative logical
path with `/` separators. `AdditionalTemplateFiles` indexes compiler-supplied
`AdditionalText` inputs by full path (using the platform's path case rules),
reads their `SourceText`, and resolves entry templates and nested includes or
extensions through the same index. Neither entry discovery nor composition
opens arbitrary project files.

## Generation pipeline

```text
Assembly PugTemplateAttribute declarations
    + AdditionalTextsProvider files
    + global analyzer configuration
    -> validate declarations and resolve project-relative template paths
    -> find entry text among AdditionalFiles
    -> LoweringRequestFactory.CreateForSourceGeneration(ITypeSymbol, path, options)
    -> TemplateComposer.Compose -> Parser.Parse -> DocumentLowerer.Lower
    -> Pug.Generated implementation and Pug.Templates export fragment
    -> one Pug.Templates metadata fragment when implementations are generated
```

The lowering request derives fully qualified type syntax and public readable
data-property metadata from the consuming compilation's `ITypeSymbol`. Its
deterministic holder name hashes the normalized project-relative template
path and data type, so different export names for that pair share one
implementation. `DocumentLowerer.Lower` receives a `null` dependency
collector: Roslyn owns the consuming compilation's references. The generator
passes Roslyn's cancellation token through text loading, composition, parsing,
and lowering; it is not stored in the lowering request or options.

For each export, `TemplateCatalogEmitter.Emit` creates a separate partial
`Pug.Templates` fragment with a cached direct method-group delegate.
`EmitMetadata` creates the partial fragment that carries type-level generated
code and coverage attributes. The lowerer emits only the implementation
holder and render method; runtime compilation calls it without emitting a
catalog. Sources are added as UTF-8 with deterministic hint names:
`Template_<hash>.g.cs`, `Pug.Templates.Export.<member>.g.cs`, and
`Pug.Templates.Metadata.g.cs`.

## Diagnostics

| ID | Cause | Location |
| --- | --- | --- |
| `PUG001` | Invalid attribute arguments, data type, export name, or resolved path | Attribute declaration |
| `PUG002` | Entry template is absent from `AdditionalFiles` or its text is unavailable | Attribute declaration |
| `PUG003` | Composition, parsing, or lowering raises a source diagnostic | PUG source position when available; otherwise the attribute declaration |
| `PUG004` | Invalid generator configuration | No source location |
| `PUG005` | Duplicate export name | Later attribute declaration |

`SourceException` diagnostics retain their severity. The generator maps their
one-based line and column to a Roslyn location in the registered additional
file, clamping out-of-range positions. A declaration error does not prevent
other declarations from being processed.
