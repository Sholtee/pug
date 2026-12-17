# Source Generator Output

Each example pairs a `PugTemplate` declaration with the property it generates
in `Pug.Templates`. The examples adjust whitespace for readability.

## Template with a model

This declaration exports `Views/Page.pug` as `Pug.Templates.Page` with
`Example.PageData` as its model.

```csharp
using Example;
using Pug;

[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

```csharp
#pragma warning disable

namespace Pug
{
    public static partial class Templates
    {
        public static global::Pug.AsyncRenderDelegate<global::Example.PageData> Page { get; } =
            global::Pug.Generated.Template_E5FF89691EFF4E7ED51D7951BA59698EAFA4BDDC353356C5444A4967B69BABE1.RenderAsync;
    }
}
```

## Template without a model

When the declaration omits the model type, the delegate uses `Pug.EmptyModel`.
Only the generated property signature is shown.

```csharp
using Pug;

[assembly: PugTemplate("Views/Hello.pug", "Hello")]
```

```csharp
public static global::Pug.AsyncRenderDelegate<global::Pug.EmptyModel> Hello { get; }
```

## Template catalog

Each export adds a read-only property in its own partial declaration of
`Pug.Templates`. The property holds a delegate to the
[`RenderAsync` method](../ASTLowerer/GeneratedCode.md#render-method) on the
[template class](../ASTLowerer/GeneratedCode.md#template-class).

When at least one template is generated, the catalog attributes appear
once in a separate declaration.

```csharp
#pragma warning disable

namespace Pug
{
    [global::System.CodeDom.Compiler.GeneratedCodeAttribute("Pug.NET", "1.0.0.0")]
    [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute]
    public static partial class Templates
    {
    }
}
```
