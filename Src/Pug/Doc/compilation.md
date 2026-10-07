# Runtime compilation

The public runtime compilation API is in `Pug.Compilation`.
`TemplateCompiler` compiles files, UTF-8 streams, and template text into
reusable delegates. Model properties are bound when the template is compiled,
so the model type is part of the compilation call:

```csharp
using Pug;
using Pug.Compilation;

TemplateCompiler compiler = new(CompilationOptions.Default);
AsyncRenderDelegate<PageData> page = compiler.CompileFile<PageData>("Views/Page.pug");

await page(output, new RenderingOptions<PageData> { Model = data });
```

A template that does not use model data can be compiled without a type
argument. Its renderer accepts non-generic `RenderingOptions` containing the filter
registry:

```csharp
AsyncRenderDelegate greeting = compiler.CompileText("h1 Hello");
await greeting(output, new RenderingOptions());
```

Every `TemplateCompiler` compilation method accepts an optional cancellation
token. Cancelling compilation throws `OperationCanceledException`:

```csharp
using System.Threading;

AsyncRenderDelegate<PageData> page = compiler.CompileFile<PageData>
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

Each `TemplateCompiler` caches assembly information to reduce setup work across
compilations.

### Template source loading

`CompilationOptions.SourceFactory` can replace filesystem reads for entry
files, includes, and inherited templates. Supplied source documents retain
absolute paths so relative references resolve consistently.

Each compiler caches included Pug fragments and inherited layouts for reuse
across compilations, including filtered literal content within those fragments.
Entry templates are read afresh for each compilation.

All referenced sources, including filtered literal includes and custom factory
results, must remain unchanged for the compiler's lifetime. Create a new
`TemplateCompiler` after changing them.

### Generated identifiers

`CompilationOptions.CodeGeneration.InternalVariableNamePrefix` changes the
prefix reserved for PUG's generated names. Set it before constructing the
`TemplateCompiler`:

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

### Isolated assembly loading

PUG's default assembly loader does not use a dedicated
`System.Runtime.Loader.AssemblyLoadContext`.

Some test runners and plug-in hosts load model types in an isolated context.
In these environments, supply an `IAssemblyLoader` that loads compiled templates
in the model assembly's context and resolves dependencies in the referencing
assembly's context. This keeps the template and application model types
compatible:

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

Implement `Load` to load a compiled template assembly and `Resolve` to find a
dependency by assembly identity. `Load` receives the model assembly; `Resolve`
receives the assembly that needs the dependency. Both methods must support
concurrent calls.

## Compilation lifecycle

Compilation is synchronous. The returned delegate keeps the template content
from that compilation; later source changes do not affect it. Reuse the delegate
for subsequent renders. You can invoke it concurrently when its output streams,
model objects, and filters are safe for concurrent use.

Every compilation loads a new assembly, even for the same template name. PUG
does not cache compiled renderers, reload templates automatically, or unload
compiled assemblies.

Runtime compilation requires dynamic code generation and is not compatible
with Native AOT. Use [source-generated templates](source-generation.md) when
dynamic code generation is unavailable.

Compiler diagnostics from embedded C# expressions and unbuffered statements
are mapped back to their original Pug locations. See
[diagnostics](diagnostics.md) for the exception and diagnostic model.
