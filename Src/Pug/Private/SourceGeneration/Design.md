# Source Generator Design

`PugSourceGenerator` is a Roslyn incremental generator that turns assembly-level
`PugTemplateAttribute` declarations and registered `AdditionalFiles` into template
implementations and a public `Pug.Templates` catalog. It shares composition,
parsing, and AST lowering with runtime compilation.

See [Composition/Design.md](../Composition/Design.md) for template composition,
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for the lowering contract, and
[GeneratedCode.md](GeneratedCode.md) for declaration and output examples.

## Key classes

The generator works with stable snapshots of declarations, configuration, C#
parse options, and registered sources. Cached inputs and results must remain
unchanged when a new snapshot arrives from the build host.

Every generation retains its source snapshot, C# parse options, lowering request,
and generation identity, including on failure. Composition results retain their
diagnostics and any available content. A lowered implementation becomes available
only after composition and parsing complete without errors.

| Class | Purpose |
| --- | --- |
| [PugSourceGenerator](PugSourceGenerator.cs) | Connects incremental inputs, coordinates generation, and publishes sources and diagnostics. |
| [TemplateDeclaration](TemplateDeclaration.cs) | Defines a validated template path, model type, and export name from an attribute declaration. |
| [GeneratorOptions](GeneratorOptions.cs) | Supplies project location and naming configuration from MSBuild. |
| [AdditionalTemplateFiles](AdditionalTemplateFiles.cs) | Provides source resolution and diagnostic locations within the registered file snapshot. |
| [TemplatePath](TemplatePath.cs) | Defines the shared path identity policy for registered sources and generation dependencies. |
| [TemplateGeneration](TemplateGeneration.cs) | Associates a template's generation result and diagnostics with its tracked dependencies. |
| [TemplateCatalogEmitter](TemplateCatalogEmitter.cs) | Publishes named template exports and their catalog metadata. |
| [GeneratorDiagnostics](GeneratorDiagnostics.cs) | Defines the generator's diagnostic IDs and messages. |

The generator supplies the model description, source access, and the consumer's
`CSharpParseOptions` from `ParseOptionsProvider` to the shared pipeline.
`TemplateComposer` owns includes and inheritance, `Parser` owns template
structure, and `DocumentLowerer` owns translation to C#. `TemplateCatalogEmitter`
adds the public catalog. The consumer's C# compiler owns assembly references and
compilation of the published sources.

`AdditionalTemplateFiles` and `TemplateGeneration` use the same `TemplatePath`
normalization and platform comparison rules so file lookup and dependency tracking
agree on source identity. Declaration-relative resolution and project containment
validation remain the responsibility of `TemplateDeclaration`.

## Workflow

```mermaid
flowchart TD
    attributes["Assembly template attributes"] --> declarations["TemplateDeclaration: requested exports"]
    files["AdditionalFiles"] --> sources["AdditionalTemplateFiles: registered source snapshot"]
    config["MSBuild properties"] --> options["GeneratorOptions"]
    declarations --> generator["PugSourceGenerator: coordinate generation and reuse"]
    sources --> generator
    options --> generator
    parseOptions["Consumer C# parse options"] --> generator
    generator --> pipeline["Shared composition, parsing, and lowering"]
    pipeline --> result["TemplateGeneration: result, diagnostics, and dependencies"]
    result --> implementations["C# template implementations"]
    result --> catalog["TemplateCatalogEmitter: Pug.Templates exports"]
    declarations --> catalog
    result --> diagnostics["Roslyn diagnostics"]
```

## Change tracking and caching

The IDE or build host supplies updated declarations, model types, registered
files, analyzer configuration, and C# parse options. Reuse has two distinct scopes:

| Reused result | Lifetime and validity |
| --- | --- |
| Parsing and lowering | May survive generation updates while the entry path, model shape, variable prefix, C# parse options, and dependency fingerprints remain unchanged. |
| Referenced-template tokenization and completed fragments | Shared across templates and model types within one generation iteration's stable file snapshot. A new iteration receives a fresh cache. |

An unrelated file edit may leave parsing and lowering results reusable. Failed
results also retain their dependencies: correcting invalid content or registering
a missing source must invalidate the affected result. Cached failure must never
hide a relevant input change.

Embedded C# in entries, includes, and layouts uses the same consumer parse
options. Changes to those options, including language version and preprocessor
symbols, invalidate successful and failed generation results. Equivalent parse
options preserve reuse.

Each generation iteration owns a fresh
[TemplateCompositionCache](../Composition/TemplateCompositionCache.cs), shared by
all entries and model types in that iteration. Composition owns reuse of
tokenized referenced sources and completed include fragments, including direct
and transitive literal include content from the same snapshot.

Every entry is composed independently, with its own inheritance overrides and
cycle diagnostics. Cache hits contribute their full transitive dependencies to
that entry, including dependencies of nested includes and layouts. Template and
filtered-literal dependencies participate in change tracking, so edits invalidate
every affected generation result even when composition reused a fragment.
Reuse preserves diagnostic document identity and source locations. Composition
caches publish only successful results; the incremental parsing and lowering
cache may also retain failures under the dependency rules above.
See the [composition caching contract](../Composition/Design.md#state-and-lifetime)
for ownership and source-stability requirements.

## Design rules

- **Explicit inputs.** Entry templates, includes, and layouts come only from
  `AdditionalFiles`. Attribute paths are relative to the declaring C# file and
  must resolve inside the project directory.
- **Shared implementations.** Exports with the same resolved path and model shape
  share an implementation. Each alias keeps its own catalog
  member and diagnostic location; export names must be unique.
- **Configuration.** `Pug.props` exposes `MSBuildProjectDirectory` and
  `PugInternalVariableNamePrefix` to the generator. The project directory is
  required; an omitted or empty prefix uses the runtime default. Invalid
  configuration stops generation when template declarations are present.
- **Output boundary.** The lowerer supplies template implementations; the catalog
  emitter exposes reusable render delegates. Shared catalog metadata is published
  when at least one template is successfully lowered. Output names are
  deterministic, and cancellation flows through the pipeline.

## Diagnostics

| ID | Cause | Location |
| --- | --- | --- |
| `PUG001` | Invalid declaration or resolved path | Attribute declaration |
| `PUG002` | Entry template missing from `AdditionalFiles` or unreadable | Attribute declaration |
| `PUG003` | Composition, parsing, or lowering failure | Template source, falling back to the current export declaration |
| `PUG004` | Invalid generator configuration | No source location |
| `PUG005` | Duplicate export name | Later attribute declaration |

Template diagnostics retain their severity. Available composed content is parsed
even when earlier stages reported errors, so independent parser errors can be
reported in the same generation. Upstream diagnostics precede parser diagnostics;
warnings are reported even when generation succeeds. Unavailable content cannot
be parsed, and any source error prevents lowering. A declaration error does not
prevent other declarations from being processed.
