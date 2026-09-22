# Source-generated templates

Source generation compiles templates during the project build and exposes
cached, strongly typed render delegates. Installing the `Pug.NET` package
also supplies the generator; each template and its dependencies must be
declared as compiler inputs.

## Declare template inputs

Add the entry templates and every file they include or extend to
`AdditionalFiles` in your project file:

```xml
<ItemGroup>
  <AdditionalFiles Include="Views/**/*.pug" />
</ItemGroup>
```

If an include reads a file with another extension, register that file too.
The generator reads these inputs through the compiler and does not search the
filesystem for templates.

Declare each exported renderer with an assembly attribute. For example, if
this declaration is in `Templates.cs` beside the project file:

```csharp
using Pug;

[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

The path is relative to the C# file containing the attribute. It must resolve
inside the project directory and match a readable `AdditionalFiles` input.
Relative includes and extensions are resolved from the template file that
contains them. Paths are used as written; PUG does not add `.pug`.

The data type must be public and usable as a closed generic type argument.
The export name must be a non-keyword C# identifier other than `Templates`,
and each export name must be unique in the project. Multiple names may export
the same template and data type.

For a source-generated template without model data, declare 
`[assembly: PugTemplate("Views/Hello.pug", "Hello")]`.

## Render from the generated catalog

Each distinct template and data-type pair creates an internal implementation
in `Pug.Generated`. Each export adds a cached, strongly typed property to the
public `Pug.Templates` catalog:

```csharp
await Pug.Templates.Page(output, new RenderingOptions<PageData> { Model = data });
```

Generated implementation holders and the aggregate catalog carry
`GeneratedCodeAttribute` and `ExcludeFromCodeCoverageAttribute`. Each named
holder also carries `TemplateSourceAttribute`, whose `Path` identifies the
project-relative logical template source. Catalog properties do not carry
source metadata.

## Build diagnostics

The generator reports errors in the build output:

| ID | What to check |
| --- | --- |
| `PUG001` | Attribute path, data type, or export name is invalid. |
| `PUG002` | The entry template is missing from `AdditionalFiles` or cannot be read. |
| `PUG003` | A template, include, or extension failed to compile. The diagnostic points to the PUG file when its location is available. |
| `PUG004` | Generator configuration is invalid, including a missing absolute project directory. |
| `PUG005` | An export name is declared more than once. |

## Reference multiple template assemblies

Different referenced template assemblies can each define `Pug.Templates`.
When a consumer references more than one, assign C# reference aliases and
select the intended catalog with `extern alias`:

```csharp
extern alias emails;

await emails::Pug.Templates.Welcome(output, options);
```

## Build and runtime characteristics

The generated path uses closed generic delegates and direct method groups.
It performs no reflection, runtime discovery, dynamic loading, or dynamic
code generation and is suitable for trimming and Native AOT. Catalog
initialization is deferred until the static catalog is used.

Generated renderer scaffolding supports C# 8.0 and later. Embedded C#
expressions and statements are preserved as authored, so templates that use
newer C# features require the corresponding consuming language version.

See [reserved generated names](data-and-csharp.md#reserved-generated-names)
to configure the source generator's internal-name prefix.
