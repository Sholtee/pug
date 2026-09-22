# Rendering options

PUG renderers emit UTF-8 markup and leave the supplied output stream open.

## Pretty printing

Renderers emit compact markup by default. Set `RenderingOptions.PrettyPrint` to indent
nested markup:

```csharp
await greeting(output, new RenderingOptions
{
    PrettyPrint = true
});
```

Pretty printing may introduce significant whitespace between elements. Trusted
markup written by filters or other raw-output constructs is emitted unchanged
rather than reformatted.

For language-level rendering behavior, see [doctypes](doctype.md),
[attributes](attributes.md), [plain text](plain-text.md), and
[interpolation](interpolation.md).
