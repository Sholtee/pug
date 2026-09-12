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

await page(output, new Options<PageData>(data));
```

A template that does not use model data can be compiled without a type
argument. Its renderer accepts non-generic `Options` containing the filter
registry:

```csharp
RenderDelegate greeting = compiler.CompileText("h1 Hello");
await greeting(output, new Options());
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

## Compilation lifecycle

Compilation is synchronous and captures a snapshot of the complete template.
The resulting delegate can be reused and invoked concurrently when its output
streams, model objects, and filters are safe for concurrent use. The compiler
does not cache, reload, or unload compiled templates.

Generated renderers are loaded into the same runtime assembly-load context as
their model type, so strongly typed delegates remain compatible when the model
comes from a plug-in or test context.

Runtime compilation requires dynamic code generation and is not compatible
with Native AOT. Use [source-generated templates](source-generation.md) when
dynamic code generation is unavailable.

Compiler diagnostics from embedded C# expressions and unbuffered statements
are mapped back to their original Pug locations. See
[diagnostics](diagnostics.md) for the exception and diagnostic model.
