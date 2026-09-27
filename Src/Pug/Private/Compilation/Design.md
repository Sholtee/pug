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
entries are shared within a compiler; optional named-assembly reuse spans compilers.

| Class | Purpose |
| --- | --- |
| [TemplateCompiler](../../Public/Compilation/TemplateCompiler.cs) | Coordinates the pipeline and binds render delegates. |
| [CompilationOptions](../../Public/Compilation/CompilationOptions.cs) | Configures sources, references, code generation, loading, and reuse. |
| [Compiler](Compiler.cs) | Emits a release DLL and maps Roslyn errors to PUG diagnostics. |
| [DependencyCollector](DependencyCollector.cs) | Registers types and selects references through dependency traversal. |
| [AssemblyReferenceProvider](AssemblyReferenceProvider.cs) | Discovers and caches reference entries and resolves assemblies. |
| [AssemblyReferenceEntry](AssemblyReferenceEntry.cs) | Holds an assembly identity, path, and lazy metadata reference. |
| [CompiledAssemblyCache](CompiledAssemblyCache.cs) | Coordinates named-assembly resolution across compilers. |
| [DefaultAssemblyLoader](DefaultAssemblyLoader.cs) | Resolves dependencies, finds generated types, and loads emitted images. |

## Workflow

```mermaid
flowchart TD
    input["Source + model type + compilation options"] --> setup["Collect references and create LoweringRequest"]
    setup --> reuse{"Named-renderer reuse enabled?"}
    reuse -->|Yes, with a template name| cache{"Cached or found assembly?"}
    reuse -->|No, or anonymous| compose["Compose sources and parse the Document"]
    cache -->|No| compose
    compose --> lower["Lower to CompilationUnitSyntax; collect required types"]
    lower --> emit["Compiler.Emit: syntax + metadata references to DLL image"]
    emit --> load["AssemblyLoader.Load"]
    cache -->|Yes| bind["Bind the static render method"]
    load --> bind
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

## Assembly loading and reuse

[IAssemblyLoader](../../Public/Compilation/IAssemblyLoader.cs)
resolves dependencies using the referencing assembly as context, and discovers
and loads generated assemblies using the model assembly as context. The default
loader searches the current application domain and uses `Assembly.Load`; custom
loaders must support concurrent calls. The compiler disposes the image stream
after loading.

Named-renderer reuse is disabled by default. When enabled, normalized template
name and model type determine identity. The cache uses weak model-assembly keys
so it does not keep otherwise collectible model assemblies alive. It coordinates
resolution per generated assembly name, checking the loader before compiling.
Different identities proceed independently; failures allow retry.

The first successful renderer wins: source and options do not invalidate it.
Anonymous templates and calls without reuse receive fresh assembly names. Weak
cache keys alone do not guarantee unloading.

## Emission and diagnostics

`Compiler.Emit` uses `LanguageVersion.Latest` and a generated `.g.cs` path, emits a
release DLL, and rewinds seekable output for loading.

Emission failures retain all Roslyn diagnostics in `CompilationException`. Mapped
errors produce a wrapping `SourceException` with diagnostic IDs and one-based PUG
locations; otherwise the compilation exception is thrown directly. Composition
and parsing failures propagate with their own source diagnostics.
