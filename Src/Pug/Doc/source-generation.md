# Source-generated templates

Source generation compiles templates that are known when the project is built.
It produces cached, strongly typed delegates without runtime discovery or
dynamic code generation.

## Declare template inputs

Declare template files as additional compiler inputs so the generator can
resolve entry templates, includes, and extensions without filesystem
discovery:

```xml
<ItemGroup>
  <AdditionalFiles Include="Views/**/*.pug" />
</ItemGroup>
```

Declare each exported renderer at assembly scope with its template path, public
data type, and exported member name:

```csharp
[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

The exported member name must be a non-empty, non-keyword C# identifier. The
data type must be public because it appears in the public property signature.

## Render from the generated catalog

Each valid declaration emits an internal implementation in `Pug.Generated`
and a cached, strongly typed property on the public assembly-scoped catalog:

```csharp
await Pug.Templates.Page(output, new Options<PageData> { Data = data });
```

Generated implementation holders and the aggregate `Pug.Templates` catalog are
marked with `GeneratedCodeAttribute` and `ExcludeFromCodeCoverageAttribute`.
Each named implementation holder also carries `TemplateSourceAttribute`, whose
`Path` identifies the normalized logical template source. Catalog properties
remain free of source metadata.

Export names must be unique. Paths are normalized before matching and identity
hashing. Duplicate normalized path/data-type declarations and incompatible
source declarations of `Pug.Templates` are reported as generator diagnostics.

## Reference multiple template assemblies

Different referenced template assemblies can each define `Pug.Templates`.
When a consumer references more than one, assign C# reference aliases and
select the intended catalog with `extern alias`:

```csharp
extern alias emails;

await emails::Pug.Templates.Welcome(output, options);
```

## Build and runtime characteristics

The generated path uses closed generic delegates and direct method groups. It
performs no reflection, runtime discovery, dynamic loading, or dynamic code
generation and is suitable for trimming and Native AOT. Catalog initialization
is deferred until the static catalog is used.

Generated renderer scaffolding supports C# 8.0 and later. Embedded C#
expressions and statements are preserved as authored, so templates that use
newer C# features require the corresponding consuming language version.

See [reserved generated names](data-and-csharp.md#reserved-generated-names) to
configure the source generator's internal-name prefix.
