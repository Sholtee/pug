# Runtime compilation

## Module purpose

Runtime compilation lets an application check a PUG template against a model
type or compile it into a reusable render delegate.

## Key types

| Type | Role |
| --- | --- |
| [TemplateCompiler](../../Public/Compilation/TemplateCompiler.cs) | Reads each entry afresh and caches [layouts and includes](../Composition/README.md). Create a new compiler when referenced sources change. |
| [CompilationOptions](../../Public/Compilation/CompilationOptions.cs) | Configures source access, C# version, references and assembly loading. |
| [DependencyCollector](DependencyCollector.cs) | Tracks references for the model and the C# produced by the [lowerer](../ASTLowerer/README.md). |
| [Compiler](Compiler.cs) | Uses Roslyn to analyze C# or emit an assembly. |
| [IAssemblyLoader](../../Public/Compilation/IAssemblyLoader.cs) | Resolves dependencies and loads the emitted assembly. |
| [`CompilationResult<TModel>`](../../Public/Compilation/CompilationResult.cs) | Returns diagnostics and, on success, the render delegate. |