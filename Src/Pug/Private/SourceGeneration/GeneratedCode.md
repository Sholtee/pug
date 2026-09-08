# Source Generator Output

This document records the source-generator declaration and public catalog
output. The shared implementation holder, render-body scaffolding, and PUG
construct examples are documented in
[ASTLowerer/GeneratedCode.md](../ASTLowerer/GeneratedCode.md). The orchestration
and lowering request are documented in [Design.md](Design.md).

## Template declaration and data type

Source generation receives the template path, data type, and export member
name through the template attribute:

```csharp
[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

The generated render method is concrete rather than generic. `PageData`
belongs to the consuming compilation and is emitted as fully qualified type
syntax.

```csharp
public static global::System.Threading.Tasks.ValueTask RenderAsync(global::System.IO.Stream __output, global::Pug.Options<global::Example.PageData> __options);
```

`DocumentLowerer` emits this method in an internal `Template_<hash>`
implementation holder in the `Pug.Generated` namespace, using the same
render-body lowering as runtime compilation.

## Template catalog

Only source generation invokes `TemplateCatalogEmitter`. It emits one independent partial
catalog fragment per validated assembly declaration and caches a direct method-group delegate.
One additional empty partial fragment carries type-level generator and coverage metadata exactly
once per compilation:

```csharp
namespace Pug
{
    [global::System.CodeDom.Compiler.GeneratedCodeAttribute("Pug", "0.1.0.0")]
    [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute]
    public static partial class Templates
    {
    }
}
```

Each template-specific fragment remains attribute-free:

```csharp
namespace Pug
{
    public static partial class Templates
    {
        public static global::Pug.RenderDelegate<global::Example.PageData> Page { get; } =
            global::Pug.Generated.Template_5BA3314C86029EA19677A39D75A322C2.RenderAsync;
    }
}
```
