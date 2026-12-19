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
Pug.NET only uses files declared in `AdditionalFiles`; it does not search for
other templates automatically.

Declare each exported renderer with an assembly attribute. For example, if
this declaration is in `Templates.cs` beside the project file:

```csharp
using Pug;

[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

The path is relative to the C# file containing the attribute. It must resolve
inside the project directory and match exactly one readable `AdditionalFiles` input.
Register each file once. Overlapping globs that register the same path more than
once make it unreadable for every template that uses it.

Relative includes and extensions are resolved from the template file that
contains them. References without a file extension default to `.pug`. Ordinary
includes with other extensions insert raw, unescaped text; see [includes](includes.md).

The data type must be public and usable as a closed generic type argument.
Use an unescaped C# identifier for the export name. Reserved keywords and
`Templates` are invalid. Export names are case-sensitive, so `Page` and `page`
can coexist. Each name must be unique and cannot conflict with another export's
property getter. For example, exporting `Page` reserves `get_Page`.
Multiple names may export the same template and data type.

For a source-generated template without model data, declare
`[assembly: PugTemplate("Views/Hello.pug", "Hello")]`.

### Declare renderers in the project file

In an SDK-style C# project with `GenerateAssemblyInfo` enabled (the default),
you can put the same declarations in the `.csproj` file. Use one
`AssemblyAttribute` item per export and keep the `AdditionalFiles` inputs
shown above. Declare each export name only once across C# and the project file.

The `AdditionalFiles` glob is relative to the project directory. Pug.NET resolves
`_Parameter1` from the directory containing the SDK-generated
`<project>.AssemblyInfo.cs`. With the usual `obj/Debug/<target-framework>/`
layout, `../../../` reaches the project directory. Adjust that prefix if your
build places the generated file elsewhere.

```xml
<ItemGroup>
  <AssemblyAttribute Include="Pug.PugTemplateAttribute">
    <_Parameter1>../../../Views/Page.pug</_Parameter1>
    <_Parameter2>MyApp.PageData</_Parameter2>
    <_Parameter2_TypeName>System.Type</_Parameter2_TypeName>
    <_Parameter3>Page</_Parameter3>
  </AssemblyAttribute>
  <AssemblyAttribute Include="Pug.PugTemplateAttribute">
    <_Parameter1>../../../Views/Hello.pug</_Parameter1>
    <_Parameter2>Hello</_Parameter2>
  </AssemblyAttribute>
</ItemGroup>
```

For a typed renderer, use the fully qualified model name. MSBuild 17.7 or
later supports `_Parameter2_TypeName` and emits `typeof(MyApp.PageData)`.
For a model-free renderer such as `Hello`, the second argument is the export
name. See the [MSBuild assembly attribute reference](https://learn.microsoft.com/en-us/visualstudio/msbuild/writecodefragment-task).

A fixed relative path works in a top-level `ItemGroup`. If your build can move
the intermediate directory, you can compute the path in a target. For example,
replace the `Hello` item above with this target at project scope. It runs just
before the SDK collects assembly attributes and computes the path from
`$(IntermediateOutputPath)`, where the SDK writes the assembly info file by default.

```xml
<Target Name="DeclareHelloTemplate" BeforeTargets="GetAssemblyAttributes">
  <ItemGroup>
    <AssemblyAttribute Include="Pug.PugTemplateAttribute">
      <_Parameter1>$([MSBuild]::MakeRelative('$(IntermediateOutputPath)', '$(MSBuildProjectDirectory)/Views/Hello.pug'))</_Parameter1>
      <_Parameter2>Hello</_Parameter2>
    </AssemblyAttribute>
  </ItemGroup>
</Target>
```

## Render from the generated catalog

Each export adds a property containing a strongly typed render delegate to
`Pug.Templates`. The `memberName` parameter of `PugTemplateAttribute` determines
the property name: `"Page"` in the declaration above generates
`Pug.Templates.Page`. The delegate is cached, so you can reuse it for every render:

```csharp
await Pug.Templates.Page(new RenderRequest<PageData> { Output = output, Model = data }, RenderOptions.Default);
```

When a declaration omits the model type, the catalog exposes an
`AsyncRenderDelegate<EmptyModel>`. Use `RenderRequest.Empty` with the desired
output stream for that invocation.

```csharp
await Pug.Templates.Hello(RenderRequest.Empty with { Output = output }, options);
```

Generated template code is marked as autogenerated and excluded from code
coverage.

## Build diagnostics

The generator reports template errors and warnings in the build output. When
recovery is possible, it continues checking the template for independent errors
so you can fix several problems in one edit. A template with errors produces no
renderer; warnings alone do not prevent generation.

Template diagnostics retain their `PUG0xx` codes in build output, along with
their messages, severities, and available template locations. For example,
`include Missing.pug` reports `PUG018` when the included file cannot be resolved.
Embedded C# syntax errors retain their original Roslyn `CSxxxx` identifiers.
The C# compiler reports [warnings in template code](diagnostics.md) at the
original template location using your project's warning settings.

Source-generator-specific diagnostics use the `PUG9xx` range. Use the diagnostic
ID to identify the problem:

| ID | What to check |
| --- | --- |
| `PUG901` | Attribute path, data type, or export name is invalid. |
| `PUG902` | The entry template is missing, registered more than once, or unreadable. |
| `PUG903` | Generator configuration is invalid, including a missing absolute project directory. |
| `PUG904` | An export name conflicts with another export or its getter. |

See the [diagnostic code reference](diagnostics.md#diagnostic-codes) for template
and source-generator codes.

## Reference multiple template assemblies

Different referenced template assemblies can each define `Pug.Templates`.
When a consumer references more than one, assign C# reference aliases and
select the intended catalog with `extern alias`:

```csharp
extern alias emails;

await emails::Pug.Templates.Welcome(output, options);
```

## Build and runtime characteristics

Source-generated templates require no runtime compilation and support trimming
and Native AOT when the model and template expressions are compatible.
[`JsonModel` and `dynamic` expressions](data-and-csharp.md#json-models-and-dynamic-properties)
are not compatible with Native AOT; use statically typed models instead.

Source generation requires C# 8.0 or later. If your templates use newer C#
features, configure your project to use the corresponding language version.
Embedded C# in templates, includes, and layouts uses your project's C# parse
options, including `LangVersion` and preprocessor symbols from `DefineConstants`.
Changing these settings regenerates the templates.

See [reserved generated names](data-and-csharp.md#reserved-generated-names)
to configure the source generator's internal-name prefix.
