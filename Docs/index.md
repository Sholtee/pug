# Pug.NET

[![Pug.NET on NuGet](https://img.shields.io/nuget/v/Pug.NET?label=Pug.NET)](https://www.nuget.org/packages/Pug.NET)
[![Pug.NET.Cli on NuGet](https://img.shields.io/nuget/v/Pug.NET.Cli?label=Pug.NET.Cli)](https://www.nuget.org/packages/Pug.NET.Cli)
[![Pug.Tooling.Common on NuGet](https://img.shields.io/nuget/v/Pug.Tooling.Common?label=Pug.Tooling.Common)](https://www.nuget.org/packages/Pug.Tooling.Common)

Pug.NET is a .NET implementation of the Pug template language. It uses C# for template
expressions and supports both runtime compilation and source-generated templates.

Pug.NET is inspired by Pug syntax, but it intentionally diverges from PugJS where
.NET semantics or simpler syntax fit better. If you are moving existing PugJS
templates, start with the [PugJS migration guide](pugjs-migration.md).

## Get started

To render templates from the command line, follow the [pugc user guide](pugc.md).

Install the [`Pug.NET`](https://www.nuget.org/packages/Pug.NET) package from
NuGet. See the [installation guide](installation.md) for .NET CLI, Visual
Studio Package Manager Console, and project-file instructions.

### Compile and render a template

`TemplateCompiler` and its generic extension methods compile template
text, files, and UTF-8 streams into results containing diagnostics and reusable
asynchronous render delegates. Use `EmptyModel` for templates without model data:

```csharp
using Pug;
using Pug.Compilation;

TemplateCompiler compiler = new(CompilationOptions.Default);
CompilationResult<EmptyModel> greeting = compiler.CompileText<EmptyModel>("h1 Hello");

if (greeting.IsSuccess)
{
    string html = await greeting.RenderDelegate.RenderStringAsync(EmptyModel.Instance, RenderOptions.Default);
    // html is "<h1>Hello</h1>".
}
```

`RenderStringAsync` returns the complete rendered markup as a string. To write
directly to a stream, use `await greeting.RenderDelegate(RenderRequest.Empty with { Output = output }, options)`.
See [rendering options](rendering.md) for output choices and pretty printing.

`RenderOptions.Default` provides shared settings with no filters and pretty
printing disabled. Create customized settings with a `with` expression or
`WithFilter`/`WithFilters`; the shared defaults remain unchanged.

Keep the compiled delegate and reuse it for subsequent renders. Reusing the same
`TemplateCompiler` also reuses cached include fragments and inherited layouts
across compilations. All referenced sources, including filtered literal includes,
must remain unchanged for the compiler's lifetime; create a new compiler after
changing them. See
[runtime compilation](compilation.md) for configuration and caching details.

### Render model data

Compile the template with its public model type. Public readable model
properties are available directly in template expressions:

```csharp
public sealed record PageData(string Title);

TemplateCompiler compiler = new(CompilationOptions.Default);
CompilationResult<PageData> page = compiler.CompileText<PageData>("h1= Title");

if (page.IsSuccess)
{
    string html = await page.RenderDelegate.RenderStringAsync(new PageData("Welcome"), RenderOptions.Default);
    // html is "<h1>Welcome</h1>".
}
```

Expressions are C#, not JavaScript. See [template data and C#](data-and-csharp.md)
for the data contract, expression continuations, typed bindings, and embedded
C# statements.

## Learn the language

| Topic | Description |
| --- | --- |
| [Pug basics](basics.md) | Learn tags, indentation, attributes, text, values, and control flow |
| [Language reference](language-reference.md) | Browse every language feature, organized like the PugJS reference |
| [Template data and C#](data-and-csharp.md) | Use model data and C# expressions in templates and see which names are in scope |

## Compile templates

| Mode | Use it when | Supports Native AOT |
| --- | --- | --- |
| [Runtime compilation](compilation.md) | Your application loads templates from files, streams, or text at runtime | No |
| [Source-generated templates](source-generation.md) | Your templates are known at build time | Yes |

Both modes produce strongly typed render delegates and use the same rendering
options.
If compilation fails, use the [diagnostics guide](diagnostics.md) to locate the
error in your template.

## Render templates

| Topic | Description |
| --- | --- |
| [Rendering options](rendering.md) | Render to strings or streams and configure pretty printing |
| [Filters](filters.md) | Transform text into markup during rendering |

## Migration and API

| Topic | Description |
| --- | --- |
| [PugJS migration guide](pugjs-migration.md) | Port templates, connect typed .NET models, and check compatibility |
| [API reference](xref:Pug) | Browse the generated public API documentation |
