# Source Generator Output

This document shows source-generator declarations and public catalog output.
See [ASTLowerer/GeneratedCode.md](../ASTLowerer/GeneratedCode.md) for shared holders,
render-body scaffolding, and PUG examples, and [Design.md](Design.md) for
orchestration and lowering requests.

## Template declaration and data type

The template attribute supplies the path, data type, and export member name:

```csharp
[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

The render method is concrete, not generic. The consuming compilation's
`PageData` is emitted as fully qualified type syntax.

The two-argument attribute selects `global::Pug.EmptyModel` from the consuming
compilation and exports `AsyncRenderDelegate<EmptyModel>` through the same path.

```csharp
public static global::System.Threading.Tasks.ValueTask RenderAsync(global::Pug.RenderRequest<global::Example.PageData> __pug_request, global::Pug.RenderOptions __pug_options);
```

`DocumentLowerer` places this method in an internal `Pug.Generated.Template_<hash>`
holder, using the same render-body lowering as runtime compilation.

## Template catalog

Only source generation calls `TemplateCatalogEmitter`. It emits an independent partial
catalog fragment per validated assembly declaration and caches a direct method-group delegate.
One empty partial fragment carries type-level generator and coverage metadata once per compilation:

```csharp
namespace Pug
{
    [global::System.CodeDom.Compiler.GeneratedCodeAttribute("Pug.NET", "0.1.0.0")]
    [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute]
    public static partial class Templates
    {
    }
}
```

Template-specific fragments have no attributes:

```csharp
namespace Pug
{
    public static partial class Templates
    {
        public static global::Pug.AsyncRenderDelegate<global::Example.PageData> Page { get; } =
            global::Pug.Generated.Template_5BA3314C86029EA19677A39D75A322C2.RenderAsync;
    }
}
```
