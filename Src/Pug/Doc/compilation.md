# Runtime compilation

The public runtime compilation API is in `Pug.Compilation`.
`TemplateCompiler` compiles files, UTF-8 streams, and template text into
reusable delegates. Model properties are bound when the template is compiled,
so the model type is part of the compilation call:

```csharp
using Pug;
using Pug.Compilation;

TemplateCompiler compiler = new(CompilationOptions.Default);
RenderDelegate<PageData> page = compiler.CompileFile<PageData>("Views/Page.pug");

await page(output, new RenderingOptions<PageData> { Model = data });
```

A template that does not use model data can be compiled without a type
argument. Its renderer accepts non-generic `RenderingOptions` containing the filter
registry:

```csharp
RenderDelegate greeting = compiler.CompileText("h1 Hello");
await greeting(output, new RenderingOptions());
```

Every `TemplateCompiler` compilation method accepts an optional cancellation
token. Cancellation stops composition, parsing, lowering, or Roslyn compilation
and throws `OperationCanceledException`:

```csharp
using System.Threading;

RenderDelegate<PageData> page = compiler.CompileFile<PageData>
(
    "Views/Page.pug",
    cancellationToken
);
```

## Configure compilation

### Additional assembly references

`CompilationOptions.References` adds assemblies available to inline C#
expressions. It accepts loaded `Assembly` instances, so an application can use
its own assembly-loading mechanism and pass the result to PUG:

```csharp
using System.Reflection;

Assembly templateHelpers = Assembly.LoadFrom("Plugins/TemplateHelpers.dll");

CompilationOptions options = new()
{
    References = [templateHelpers]
};
```

Framework references, the model assembly, and assemblies required by generated
code are collected automatically. Additional assemblies must be non-dynamic
and have physical assembly files. Their direct dependencies must also be
loadable.

Reusing a `TemplateCompiler` reuses framework and application assembly metadata 
while each compilation independently selects its references and collects
dependencies.

### Template source loading

`CompilationOptions.SourceFactory` can replace filesystem reads for entry
files, includes, and inherited templates. Supplied source documents retain
absolute paths so relative references resolve consistently.

### Generated identifiers

`CompilationOptions.CodeGeneration.InternalVariableNamePrefix` changes the
prefix reserved for parameters and locals in runtime-generated C#.
`TemplateCompiler` snapshots the value when it is constructed:

```csharp
CompilationOptions options = new()
{
    CodeGeneration = new CodeGenerationOptions
    {
        InternalVariableNamePrefix = "_custom_"
    }
};
TemplateCompiler compiler = new(options);
```

See [reserved generated names](data-and-csharp.md#reserved-generated-names)
for the equivalent source-generation setting and the identifiers that template
authors must avoid.

### Reuse named templates

Set `CompilationOptions.ReuseNamedRenderers` to reuse a named runtime template
that has already been loaded in the scope selected by the compiled assembly
loader:

```csharp
CompilationOptions options = new()
{
    ReuseNamedRenderers = true
};
TemplateCompiler compiler = new(options);
```

The normalized non-empty `SourceDocument.Name` and model type identify the
generated assembly. Concurrent compiler instances targeting the same identity
share one compilation. The first successfully loaded renderer remains associated
with that identity for the lifetime of the model assembly, so later source,
reference, source-factory, and code-generation option changes are not observed.

`CompileFile` uses its supplied path as the logical document name. `Compile` and
`CompileText` participate only when supplied a `SourceDocument` with a non-empty
name. Anonymous stream and text templates are always compiled independently.

### Isolated assembly loading

By default, PUG searches the current application domain and loads generated
assemblies using the APIs available in .NET Standard 2.0. This portable behavior
does not select a dedicated `System.Runtime.Loader.AssemblyLoadContext`.

When a model type belongs to a dedicated context, supply an
`IAssemblyLoader` that finds and loads generated assemblies in the
context associated with the supplied model assembly, and resolves dependencies
in the context of the assembly declaring each reference. This is required by some
test runners and plug-in hosts to preserve runtime type identity:

```csharp
CompilationOptions options = CompilationOptions.Default with
{
    AssemblyLoader = new AssemblyLoadContextLoader()
};
TemplateCompiler compiler = new(options);
```

The repository test project contains a complete, tested
[AssemblyLoadContext implementation](https://github.com/Sholtee/pug/blob/master/Tests/Pug.Tests/TestUtilities/AssemblyLoadContextLoader.cs)
that can be copied into a .NET Core or modern .NET application.

The loader implements three operations: `Find` locates a generated type, `Load`
loads an emitted assembly image, and `Resolve` resolves a dependency by assembly
identity. `Find` and `Load` receive the model assembly; `Resolve` receives the
referencing assembly, including at each step of transitive dependency traversal.
All operations must support concurrent calls.

## Compilation lifecycle

Compilation is synchronous and captures a snapshot of the complete template.
The resulting delegate can be reused and invoked concurrently when its output
streams, model objects, and filters are safe for concurrent use. The compiler
does not reload or unload compiled templates. It does not reuse runtime
compilations unless `CompilationOptions.ReuseNamedRenderers` is enabled for a
named template.

The assembly loader controls dependency resolution and where generated renderers
are loaded.
Use a context-aware implementation when the model comes from an isolated
plug-in or test context so strongly typed delegates retain compatible runtime
type identities.

Runtime compilation requires dynamic code generation and is not compatible
with Native AOT. Use [source-generated templates](source-generation.md) when
dynamic code generation is unavailable.

Compiler diagnostics from embedded C# expressions and unbuffered statements
are mapped back to their original Pug locations. See
[diagnostics](diagnostics.md) for the exception and diagnostic model.
