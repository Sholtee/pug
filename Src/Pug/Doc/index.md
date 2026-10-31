# PUG

[![NuGet Version](https://img.shields.io/nuget/v/Pug.NET)](https://www.nuget.org/packages/Pug.NET)

PUG is a .NET implementation of the Pug template language. It uses C# for template
expressions and supports both runtime compilation and source-generated templates.

PUG is inspired by Pug syntax, but it intentionally diverges from PugJS where
.NET semantics or simpler syntax fit better. If you are moving existing PugJS
templates, start with the [PugJS migration guide](pugjs-migration.md).

## Get started

Install the [`Pug.NET`](https://www.nuget.org/packages/Pug.NET) package from
NuGet. See the [installation guide](installation.md) for .NET CLI, Visual
Studio Package Manager Console, and project-file instructions.

### Compile and render a template

`TemplateCompiler` and its typed and untyped extension methods compile template
text, files, and UTF-8 streams into results containing diagnostics and reusable
asynchronous render delegates:

```csharp
using Pug;
using Pug.Compilation;

TemplateCompiler compiler = new(CompilationOptions.Default);
CompilationResult greeting = compiler.CompileText("h1 Hello");

if (greeting.IsSuccess)
{
    string html = await greeting.RenderDelegate.RenderStringAsync(new RenderingOptions());
    // html is "<h1>Hello</h1>".
}
```

`RenderStringAsync` returns the complete rendered markup as a string. To write
directly to a stream, call `await greeting(output, options)` instead. See
[rendering options](rendering.md) for output choices and pretty printing.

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
    string html = await page.RenderDelegate.RenderStringAsync(new RenderingOptions<PageData> { Model = new PageData("Welcome") });
    // html is "<h1>Welcome</h1>".
}
```

Expressions are C#, not JavaScript. See [template data and C#](data-and-csharp.md)
for the data contract, expression continuations, typed bindings, and embedded
C# statements.

### Choose a compilation mode

| Mode | Use it when | Native AOT |
| --- | --- | --- |
| [Runtime compilation](compilation.md) | Templates are discovered or changed at runtime | No |
| [Source generation](source-generation.md) | Templates are known when the project is built | Yes |

Both modes produce strongly typed render delegates and use the same rendering
options.
Source-generated templates use the consuming project's C# language version and
preprocessor symbols for embedded C#.

## Learn the language

| Topic | Description |
| --- | --- |
| [PUG basics](basics.md) | Learn tags, indentation, attributes, text, values, and control flow |
| [Language reference](language-reference.md) | Browse every language feature, organized like the PugJS reference |

## .NET integration

| Topic | Description |
| --- | --- |
| [Runtime compilation](compilation.md) | Compile files, streams, or text and configure source loading |
| [Source-generated templates](source-generation.md) | Generate cached template catalogs during the build |
| [Template data and C#](data-and-csharp.md) | Models, expressions, scope, and reserved generated names |
| [Rendering options](rendering.md) | Render to strings or streams and configure pretty printing |
| [Diagnostics](diagnostics.md) | Find template errors and handle compilation failures |

## Migration and API

| Topic | Description |
| --- | --- |
| [PugJS migration guide](pugjs-migration.md) | Port templates, connect typed .NET models, and check compatibility |
| [API reference](xref:Pug) | Browse the generated public API documentation |
