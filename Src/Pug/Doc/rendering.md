# Rendering options

PUG templates can render to a string or write markup directly to a stream.

## Render to a string

Import `Pug` and call `RenderStringAsync` when you need the complete HTML as a
string:

```csharp
using Pug;

string html = await greeting.RenderStringAsync(new RenderingOptions());
```

For a template with model data, pass strongly typed options:

```csharp
string html = await greeting.RenderStringAsync(new RenderingOptions<PageData> { Model = data });
```

Both runtime-compiled and source-generated render delegates support this
extension. It uses the same model, filters, and pretty-printing settings as
rendering to a stream.

String rendering buffers the complete output in memory.

## Render to a stream

Invoke the render delegate with a stream to write directly to a file or response.
PUG writes UTF-8 markup and leaves the supplied stream open:

```csharp
await greeting(output, new RenderingOptions());
```

## Cancellation

Pass a cancellation token for each invocation, independently of the reusable
rendering options:

```csharp
await greeting(output, options, requestCancellation);
string html = await greeting.RenderStringAsync(options, requestCancellation);
```

The token is optional. Filters receive the same token as their final argument
automatically. Mixins and caller blocks can capture the render token from their
surrounding scope:

```pug
p= await LoadTitleAsync(cancellation)
```

Avoid declaring your own variable or parameter named `cancellation`: where C#
allows shadowing, that declaration hides the invocation token from your code.
PUG does not add a separate name-reservation check. Generated output and filter
checks continue to use the invocation token even if your code shadows this name.

Observed cancellation throws `OperationCanceledException` carrying the invocation
token. Output already written to the stream remains; buffered output is discarded
on cancellation or another render failure.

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
