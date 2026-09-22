# Compiler Design

Runtime compilation turns PUG sources into `RenderDelegate` or
`RenderDelegate<TModel>` instances. `TemplateCompiler` coordinates the shared
template pipeline; the internal compiler emits its Roslyn syntax into an assembly
image, and a configurable loader supplies the assembly used to bind the renderer.

See [Composition/Design.md](../Composition/Design.md) for source resolution,
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for generated syntax and source
mapping, and [SourceGeneration/Design.md](../SourceGeneration/Design.md) for the
build-time path, where the consuming compiler owns emission and references.

## Key classes

Each compilation creates a dependency collector and lowering request. Framework
metadata is shared, while the collector's mutable reference list belongs to that
operation. Optional named-assembly reuse is coordinated across compiler instances.

| Class | Purpose |
| --- | --- |
| [TemplateCompiler](../../Public/Compilation/TemplateCompiler.cs) | Accepts text, streams, or files; composes, parses, lowers, and binds the generated static render method. |
| [CompilationOptions](../../Public/Compilation/CompilationOptions.cs) | Configures source access, extra references, code generation, assembly loading, and named-renderer reuse. |
| [Compiler](Compiler.cs) | Emits a release DLL with Roslyn and translates mapped compiler errors into PUG diagnostics. |
| [DependencyCollector](DependencyCollector.cs) | Registers types and recursively collects assembly dependencies. |
| [AssemblyReferenceList](AssemblyReferenceList.cs) | Maintains compilation metadata references by case-insensitive simple assembly name. |
| [ReferenceAssemblies](ReferenceAssemblies.cs) | Discovers framework contract assemblies and the active runtime's managed assemblies. |
| [CompiledAssemblyCache](CompiledAssemblyCache.cs) | Coordinates one successful assembly resolution per model assembly and generated assembly name. |
| [DefaultCompiledAssemblyLoader](DefaultCompiledAssemblyLoader.cs) | Finds generated types in loaded assemblies and loads emitted assembly images. |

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

Model-free overloads use the same typed pipeline with an internal object
placeholder and wrap the result in a non-generic delegate. Compilation receives a
cancellation token and passes it through composition, parsing, lowering, and emit.

## Metadata references

`DependencyCollector.CreateDefault` starts with a copy of the shared framework
reference list. The compiler adds explicit `CompilationOptions.References`, and
the runtime lowering request and lowering rules register the model and generated
code's required types. Adding a new assembly recursively visits its dependencies;
already satisfied references stop traversal.

`ReferenceAssemblies` prefers installed reference assemblies for the active
framework. For .NET reference packs, it selects the highest installed version
matching the runtime's major and minor version. When reference assemblies are
unavailable, it falls back to managed DLLs in the runtime directory.

`AssemblyReferenceList` reuses an existing reference when its version satisfies
the requested version. Runtime-provided assemblies have a separate shared cache,
so dependency traversal does not add runtime implementation assemblies over the
framework contracts already supplied to compilation. Additional assemblies need
physical files; dynamic assemblies are rejected.

## Assembly loading and reuse

[ICompiledAssemblyLoader](../../Public/Compilation/ICompiledAssemblyLoader.cs)
separates assembly discovery and loading from compilation. Both operations receive
the model assembly as their loading context. The default implementation searches
the current application domain and loads an image with `Assembly.Load`; a custom
loader can integrate with an isolated loading scope and must support concurrent
calls. The compiler owns the temporary image stream and disposes it after loading.

Named-renderer reuse is disabled by default. When enabled, the normalized template
name and model type determine the generated identity. `CompiledAssemblyCache`
scopes entries to the model assembly using a `ConditionalWeakTable`, then uses a
concurrent dictionary of `Lazy<Assembly>` operations to coordinate each assembly
name. A miss asks the loader for an existing generated type before compiling.
Unrelated template identities can compile independently; failed operations are
removed so a later call can retry.

The first successfully resolved renderer wins for that identity. Source content
and compilation options are not cache keys, so later changes do not invalidate
the renderer. Anonymous templates and calls with reuse disabled always compile
independently with fresh assembly names. The cache's weak model-assembly key does
not itself guarantee unloading; assembly lifetime also depends on the loader and
remaining references.

## Emission and diagnostics

`Compiler.Emit` creates a syntax tree using `LanguageVersion.Latest` and a
generated `.g.cs` path, then emits a release-optimized DLL to the supplied stream.
Successful emission rewinds seekable output for the loader.

On failure, a `CompilationException` retains all Roslyn diagnostics. Errors with
valid mapped paths are also converted to `SourceDiagnostic` values with diagnostic
IDs and one-based PUG locations. If any mapped errors exist, a `SourceException`
exposes them and keeps the compilation exception as its inner exception; otherwise
the compilation exception is thrown directly. Composition and parsing failures
already carry their own source diagnostics and propagate without reaching emit.
