# Pug.Tooling.Common

**Preview** — For experimental use. The filter provider API may change between previews.

Use this package to author a filter provider for the Pug.NET command-line tool or IPC host. Reference the package version matching the host, then implement `Pug.Tooling.Common.IFilterProvider` in a public, non-generic class with a public parameterless constructor.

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

The package supports .NET Standard 2.0 and .NET 10. Set `<EnableDynamicLoading>true</EnableDynamicLoading>` in the provider project and publish it with `dotnet publish MyFilters.csproj -c Release -o filters` to keep its dependency manifest and private dependencies together. Pass `--filter-provider "filters/MyFilters.dll, TextFilters"` to `pugc`, or add the same string to the IPC compiler's `filterProviders` option.

In an application, call `RenderOptions.Default.WithFilterProvider(new TextFilters())` to register the same filters. Applications that register delegates directly with `WithFilter` or `WithFilters` only need the `Pug.NET` package.
