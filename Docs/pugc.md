# Render templates with pugc

[![Pug.NET.Cli on NuGet](https://img.shields.io/nuget/v/Pug.NET.Cli?label=Pug.NET.Cli)](https://www.nuget.org/packages/Pug.NET.Cli)

Use the `pugc` command from the `Pug.NET.Cli` .NET tool to render templates directly to files. A single command can render several templates or produce several pages from one template by giving it different JSON models.

## Install and render your first page

With the .NET 11 SDK installed, run the following command to make `pugc` available from any directory.

```console
dotnet tool install --global Pug.NET.Cli --prerelease
```

For a project-local installation, run these commands in the project directory. Skip the first command if the project already has a tool manifest.

```console
dotnet new tool-manifest
dotnet tool install --local Pug.NET.Cli --prerelease
```

Commit the manifest so other contributors can install the same version with `dotnet tool restore`. For a local tool, replace `pugc` in the examples with `dotnet tool run pugc --`.

Create `views/index.pug` with this content.

```pug
h1 Welcome
```

From the directory containing `views`, run the following command.

```console
pugc --template views/index.pug --output-directory dist
```

The compiler creates `dist/views/index.html` containing `<h1>Welcome</h1>`. Add `--prettify` to indent the markup. Run `pugc --help` for the full option list.

## Render several pages with JSON data

Each `--template` starts a group. A template with no model renders once. Within a group, each `--model-json` or `--model-file` supplies one JSON object and produces one page. Read its properties through `JsonData`, as in this `views/greeting.pug` template.

```pug
p Hello, #{JsonData.name}!
```

Save `{"name":"Lin"}` in `models/lin.json`. This PowerShell command renders two greetings and the model-free index page from the first example.

```powershell
pugc --output-directory dist --root views `
  --template views/greeting.pug `
    --model-json '{"name":"Ada"}' --name ada `
    --model-file models/lin.json --name lin `
  --template views/index.pug
```

| Output file | Contents |
| --- | --- |
| `dist/ada.html` | `<p>Hello, Ada!</p>` |
| `dist/lin.html` | `<p>Hello, Lin!</p>` |
| `dist/index.html` | `<h1>Welcome</h1>` |

Place `--name` immediately after the model it names, or after `--template` for a model-free page. For nested objects and property naming rules, see [JSON models and dynamic properties](data-and-csharp.md#json-models-and-dynamic-properties).

## Choose output paths and filenames

Relative input paths resolve from the working directory. `--root` controls which part of each template path appears under `--output-directory`. It defaults to the working directory, and every template must be inside it. For example, `views/blog/post.pug` renders to `dist/views/blog/post.html` by default and to `dist/blog/post.html` with `--root views`. In both commands, pass `--template views/blog/post.pug`.

Use `--name` to choose a filename in the same output subdirectory. An explicit extension always wins. Otherwise, `pugc` uses the name you supplied or the template basename and selects an extension after resolving includes and layouts.

| [Doctype](doctype.md) and root element | Extension |
| --- | --- |
| `doctype`, `doctype html`, or inferred HTML | `.html` |
| `strict`, `transitional`, `frameset`, `1.1`, `basic`, or `mobile` | `.xhtml` |
| `doctype plist` | `.plist` |
| `doctype svg` | `.svg` |
| A single static `plist` root with no doctype or with `doctype xml` | `.plist` |
| A single static `svg` root with no doctype or with `doctype xml` | `.svg` |
| Other `doctype xml` templates | `.xml` |
| Other fragments and unknown doctypes | `.html` |

For example, an `icon.pug` containing only `svg: circle(r="6")` produces `icon.svg`. With `--name logo` it produces `logo.svg`, and with `--name logo.xml` it produces `logo.xml`. An inline SVG in an HTML page keeps the page's `.html` extension. Choosing a filename never adds a doctype or changes the rendered markup.

After all templates compile, `pugc` checks paths case-insensitively. If two outputs share a path, an output would overwrite an input template, or a path is needed as both a file and a directory, `pugc` reports all conflicts together and writes no files.

## Read compilation diagnostics

`pugc` shows the path of the entry template being compiled.

When the compiler reports diagnostics, each item lists its source, severity, code, and message. The line and column, when available, identify the expression in the entry template, include, or layout. Here a JSON-backed page includes a partial that uses an unknown name.

```text
✖ Compiling '/site/pages/summary.pug'
    - heading.pug(1,5): Error CS0103: The name 'Title' does not exist in the current context
```

## Use types from a .NET assembly

Pass `--reference` once per DLL to make its public types available to C# expressions in every template in the batch. For example, if `views/page.pug` contains `p= Site.Helpers.PageTitle.Format(JsonData.title)` and `models/page.json` contains `{"title":"Welcome"}`, supply the DLL that defines `PageTitle`.

```console
pugc --output-directory dist --reference lib/Site.Helpers.dll --template views/page.pug --model-file models/page.json
```

The example uses the fully qualified type name `Site.Helpers.PageTitle`. You can also import its namespace with a `using` directive in the [template preamble](code.md#namespace-imports) and use `PageTitle` directly.

```pug
using Site.Helpers

p= PageTitle.Format(JsonData.title)
```

Quote assembly paths that contain spaces. If a referenced assembly depends on DLLs the compiler cannot already load, supply them with additional `--reference` options.

## Load a filter provider

[![Pug.Tooling.Common on NuGet](https://img.shields.io/nuget/v/Pug.Tooling.Common?label=Pug.Tooling.Common)](https://www.nuget.org/packages/Pug.Tooling.Common)

In a .NET class library, reference the `Pug.Tooling.Common` NuGet package matching the tool version and implement `Pug.Tooling.Common.IFilterProvider`. Set `<EnableDynamicLoading>true</EnableDynamicLoading>` in the provider project. This provider registers a filter named `upper`.

```csharp
using System.Collections.Generic;
using System.Threading.Tasks;
using Pug;
using Pug.Tooling.Common;

public sealed class TextFilters : IFilterProvider
{
    public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } =
        new Dictionary<string, AsyncFilterDelegate>
        {
            ["upper"] = request => new ValueTask<string>(request.Content.ToUpperInvariant())
        };
}
```

Publish the provider into a directory that you can deploy with the host. This includes private dependencies for providers targeting .NET Standard 2.0 as well as .NET 10.

```console
dotnet publish TextFilters.csproj -c Release -o filters
```

Keep the contents of that directory together. Pass the assembly path and fully qualified type name as one quoted argument.

```console
pugc --output-directory dist --filter-provider "filters/TextFilters.dll, TextFilters" --template views/guide.pug
```

The last comma separates the path from the type name, so the path may contain spaces or commas. Type names are case-sensitive. Include the namespace when present and use `+` between enclosing and nested types.

Use `:upper` for a filter block or `include:upper article.txt` for a filtered include. Repeat `--filter-provider` to select more providers, including different classes from the same DLL. The tool creates one instance of each selected provider per batch. Providers from the same assembly share its load context.

Providers must be public, concrete, non-generic classes with public parameterless constructors. Filter names are case-sensitive and must be unique across providers. Use trusted templates and providers because both execute .NET code in the tool process. See [filters](filters.md) for template examples.
