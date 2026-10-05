# Compiler Design

Runtime compilation turns PUG sources into `RenderDelegate` or
`RenderDelegate<TModel>` instances by composing, parsing, lowering, emitting, and
loading a generated render method.

See [Composition/Design.md](../Composition/Design.md) for source resolution,
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for generated syntax and source
mapping, and [SourceGeneration/Design.md](../SourceGeneration/Design.md) for the
build-time path, where the consuming compiler owns emission and references.

## Key classes

Each compilation owns its dependency collector and lowering request. Reference
entries and tokenized referenced templates are shared within a compiler.

| Class | Purpose |
| --- | --- |
| [TemplateCompiler](../../Public/Compilation/TemplateCompiler.cs) | Coordinates the pipeline and binds render delegates. |
| [CompilationOptions](../../Public/Compilation/CompilationOptions.cs) | Configures sources, references, code generation, and loading. |
| [Compiler](Compiler.cs) | Emits a release DLL and maps Roslyn errors to PUG diagnostics. |
| [DependencyCollector](DependencyCollector.cs) | Registers types and selects references through dependency traversal. |
| [AssemblyReferenceProvider](AssemblyReferenceProvider.cs) | Discovers and caches reference entries and resolves assemblies. |
| [AssemblyReferenceEntry](AssemblyReferenceEntry.cs) | Holds an assembly identity, path, and lazy metadata reference. |
| [DefaultAssemblyLoader](DefaultAssemblyLoader.cs) | Resolves dependencies and loads emitted images. |

## Workflow

```mermaid
flowchart TD
    input["Source + model type + compilation options"] --> setup["Collect references and create LoweringRequest"]
    setup --> compose["Compose sources and parse the Document"]
    compose --> lower["Lower to CompilationUnitSyntax; collect required types"]
    lower --> emit["Compiler.Emit: syntax + metadata references to DLL image"]
    emit --> load["AssemblyLoader.Load"]
    load --> bind["Bind the static render method"]
    bind --> output["RenderDelegate / RenderDelegate<TModel>"]
```

Model-free overloads wrap the typed pipeline with an internal object placeholder.
Cancellation flows through composition, parsing, lowering, and emission.

## Metadata references

The provider prefers installed framework reference assemblies, falling back to
runtime DLLs. Each collector starts with those references and adds explicit
references, the model, and types required by generated code.

Additional entries are cached by assembly location, sharing metadata across
assembly instances for the same path while keeping different paths separate.
Path comparison ignores case on Windows and is ordinal elsewhere; resolved
reflection assemblies are cached separately by referencing assembly and full
dependency identity, with weak referencing-assembly keys. Resolution delegates
to the configured loader and failures are not cached. Metadata
is created synchronously on first use, reused thereafter, and retried on failure.
Each compilation traverses its own dependencies and resolves only selected
entries, so previously cached additions do not become implicit inputs.

Provider caches last for the compiler's lifetime.

## Template tokenization cache

Each compiler owns a
[TemplateTokenizationCache](../Composition/TemplateTokenizationCache.cs). It
retains zero-offset tokenization for included and extended Pug sources. Entry
text is read afresh, and every compilation independently composes its cached
tokens. Sources must remain stable for the compiler's lifetime, including content
returned by a custom source factory. Create a new compiler after source changes.
See [Composition/Design.md](../Composition/Design.md#tokenization-and-fragment-caching)
for cache publication, inheritance ordering, and cycle checks.

## Assembly loading

[IAssemblyLoader](../../Public/Compilation/IAssemblyLoader.cs)
resolves dependencies using the referencing assembly as context, and loads
generated assemblies using the model assembly as context. The default
loader searches the current application domain and uses `Assembly.Load`; custom
loaders must support concurrent calls. The compiler disposes the image stream
after loading.

Every compilation receives a fresh assembly name and loads a new image.
Callers retain render delegates for reuse; the compiler does not cache renderers
or provide an unloading mechanism.

## Emission and diagnostics

`Compiler.Emit` uses `LanguageVersion.Latest` and a generated `.g.cs` path, emits a
release DLL, and rewinds seekable output for loading.

Emission failures retain all Roslyn diagnostics in `CompilationException`. Mapped
errors produce a wrapping `SourceException` with diagnostic IDs and one-based PUG
locations; otherwise the compilation exception is thrown directly. Composition
and parsing failures propagate with their own source diagnostics.
