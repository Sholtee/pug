# Compiler Design

Runtime compilation turns PUG sources into diagnostic results with reusable
`AsyncRenderDelegate<TModel>` instances on success. It connects the shared template pipeline to
C# compilation and assembly loading, so callers can render without managing
those stages themselves.

See [Composition/Design.md](../Composition/Design.md) for source resolution,
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for generated syntax and source
mapping, and [SourceGeneration/Design.md](../SourceGeneration/Design.md) for the
build-time path, where the consuming compiler owns emission and references.

## Key classes

Each compilation owns its dependency collector and lowering request. Reference
entries, tokenized referenced templates, and eligible completed include fragments
are shared within a compiler.

| Class | Purpose |
| --- | --- |
| [TemplateCompiler](../../Public/Compilation/TemplateCompiler.cs) | Coordinates compilation and diagnostics queries. |
| [TemplateCompilerExtensions](../../Public/Compilation/TemplateCompilerExtensions.cs) | Adapts streams, template text, and configured entry-file sources for typed compilation and diagnostics. |
| [TemplateDiagnostics](../../Public/Compilation/TemplateDiagnostics.cs) | Publishes an immutable diagnostic snapshot and success state. |
| [`CompilationResult<TModel>`](../../Public/Compilation/CompilationResult.cs) | Adds a reusable render delegate to successful compilation results. |
| [CompilationOptions](../../Public/Compilation/CompilationOptions.cs) | Configures sources, references, C# language version, accessibility, code generation, and loading. |
| [Compiler](Compiler.cs) | Creates C# compilations and translates Roslyn analysis and emission diagnostics. |
| [AccessCheckAttributes](AccessCheckAttributes.cs) | Adds assembly-local runtime access grants when accessibility bypass is enabled. |
| [DependencyCollector](DependencyCollector.cs) | Identifies the assembly references required by one compilation. |
| [AssemblyReferenceProvider](AssemblyReferenceProvider.cs) | Supplies reusable assembly metadata and dependency resolution. |
| [AssemblyReferenceEntry](AssemblyReferenceEntry.cs) | Associates an assembly's identity and location with its compilation metadata. |
| [DefaultAssemblyLoader](DefaultAssemblyLoader.cs) | Provides dependency resolution and assembly loading in the current application. |

## Workflow

```mermaid
flowchart TD
    input["Source + model type + compilation options"] --> template["Shared pipeline: compose, parse, and lower"]
    parseOptions["Compiler-owned C# parse options"] --> template
    template --> syntax["C# render implementation"]
    template --> dependencies["DependencyCollector: required references"]
    provider["AssemblyReferenceProvider: assembly metadata"] --> dependencies
    syntax --> compiler["Compiler: C# compilation"]
    parseOptions --> compiler
    dependencies --> compiler
    compiler --> operation{"Requested operation"}
    operation -->|Diagnostics query| analysis["C# analysis without emission"]
    analysis --> diagnostics["TemplateDiagnostics"]
    operation -->|Compile| emission["Emit assembly image"]
    emission --> loader["Assembly loader: load the compiled renderer"]
    loader --> output["CompilationResult#60;TModel#62; with render delegate"]
```

Templates without model data use `EmptyModel` through the same generic pipeline. Cancellation flows
through composition, parsing, lowering, and emission.

## C# language version

`CompilationOptions.LanguageVersion` selects the C# language version for runtime
compilation. `CompilationOptions` validates the supplied version when it is
assigned and rejects versions below the shared C# 8.0 minimum. The default is
`latest`; recognized versions and their meaning are determined by the bundled
Roslyn dependency. PUG-owned support declarations are parsed at the minimum,
independently of the caller's selection.

`TemplateCompiler` captures that selection as immutable C# parse options when it
is constructed. Its reusable composition context owns a lexer configured with those options
and a bounded temporary text buffer pool. It supplies the same options to
`Compiler` emission, so embedded C# in entries, includes, and layouts and the
generated renderer are governed by one language version.

The selection remains fixed for the compiler's lifetime, including across model
types and composition-cache reuse. Selecting another version requires a new
compiler with its own cache. Source generation has separate ownership: its parse
options come from the consuming project's compiler, as described in
[SourceGeneration/Design.md](../SourceGeneration/Design.md).

## Metadata references

`DependencyCollector` identifies each compilation's needs from the model,
explicit references, and types used by the render implementation.
`AssemblyReferenceProvider` supplies metadata, preferring installed framework
reference assemblies and falling back to runtime DLLs. Dependency resolution
belongs to the configured assembly loader.

Metadata and successful dependency resolutions may be reused for the compiler's
lifetime under these constraints:

- Metadata may be shared for the same assembly location; different locations
  remain distinct. Path identity follows platform case rules.
- Dependency resolution preserves the referencing assembly's context and the
  requested assembly identity.
- Failed resolution or metadata creation remains retryable.
- Each compilation selects its own dependencies. References cached for a previous
  compilation never become implicit inputs to a later one.

## Template composition cache

Each compiler owns a
[TemplateCompositionContext](../Composition/TemplateCompositionContext.cs), which owns its composition cache. It
shares referenced-template tokenization and completed include fragments across
compilations and model types. Entry text is read and composed afresh, with its own
dependency reporting, cycle detection, and inheritance overrides. Completed
fragments retain direct and transitive literal include content for reuse.

All referenced sources, including filtered literal includes and content returned
by a custom source factory, must remain stable for the compiler's lifetime. The
cache does not check for source changes; create a new compiler after changing any
referenced source.
See [Composition/Design.md](../Composition/Design.md#state-and-lifetime)
for cache ownership and the behavior that reuse must preserve.

## Assembly loading

[IAssemblyLoader](../../Public/Compilation/IAssemblyLoader.cs)
resolves dependencies using the referencing assembly as context, and loads
generated assemblies using the model assembly as context. The default loader
uses the current application's assembly environment; custom loaders provide an
alternative resolution and loading policy and must support concurrent calls.
The compiler owns the image stream, which is available to the loader only for
the duration of loading.

Every successful compilation produces a new assembly. Diagnostics queries do not emit or load one.
Callers retain render delegates for reuse; the compiler does not cache renderers
or provide an unloading mechanism.

## Emission and diagnostics

The compiler uses the selected C# language version and produces a release
assembly image for the loader.

Composition and parsing accumulate diagnostics before lowering. Failed parses
never reach lowering or C# compilation. Both runtime operations share model-aware
lowering, reference collection, language options, and C# compilation creation.

When a compiler opts into accessibility bypass, both operations use the same
binding policy and import non-public metadata from their selected references.
The reference selection policy still applies. Emission carries the corresponding
runtime access grants so the renderer can use direct member calls. Each emitted
assembly owns its internal grant attribute; PUG exposes no attribute type to
consumers. Source generation uses the consuming compiler's accessibility policy.

Diagnostics queries collect syntax, declaration, and binding diagnostics without
emission or assembly loading. Compilation emits directly and uses the emission
result's diagnostics, avoiding a separate analysis pass. Only compilation reports
emission-specific diagnostics.

Both operations publish immutable ordered diagnostic snapshots. All Roslyn
severities are retained; mapped diagnostics have one-based template locations,
and unmapped diagnostics remain available without a template location. Warnings
do not prevent success. Successful compilation results additionally own a reusable
render delegate; failed results have none. Cancellation and infrastructure
exceptions still propagate to the caller.
