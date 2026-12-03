# Rendering options

Pug templates can render to a string or write markup directly to a stream.

## Render to a string

Import `Pug` and call `RenderStringAsync` when you need the complete HTML as a
string:

```csharp
using Pug;

string html = await greeting.RenderStringAsync(EmptyModel.Instance, RenderOptions.Default);
```

Pass each model separately to reuse the same filters and formatting across renders.

```csharp
RenderOptions options = RenderOptions.Default;
string first = await page.RenderStringAsync(new PageData("First"), options);
string second = await page.RenderStringAsync(new PageData("Second"), options);
```

Both runtime-compiled and source-generated render delegates support this
extension. It uses the same model, filters, and pretty-printing settings as
rendering to a stream.

String rendering buffers the complete output in memory.

## Render to a stream

Invoke the render delegate with a stream to write directly to a file or response.
Pug.NET writes UTF-8 markup and leaves the supplied stream open:

```csharp
await greeting(RenderRequest.Empty with { Output = output }, RenderOptions.Default);
```

`RenderRequest.Empty` supplies `EmptyModel.Instance`, `Stream.Null`, and a
non-cancelable token. Use a `with` expression to customize the request without
changing the default. Rendering with `RenderRequest.Empty` unchanged discards
the output.

For a template with model data, include its model in the request.

```csharp
await page(new RenderRequest<PageData> { Output = output, Model = data }, options);
```

When constructing a request, set the required `Output` and `Model` properties in the object initializer.
`RenderRequest<TModel>` is a readonly struct containing those properties and an
optional `CancellationToken`. Use the shared `EmptyModel.Instance` when the
template does not need model data.

## Cancellation

Pass a cancellation token for each invocation, independently of the reusable
rendering options:

```csharp
await greeting(RenderRequest.Empty with { Output = output, CancellationToken = requestCancellation }, options);
string html = await greeting.RenderStringAsync(EmptyModel.Instance, options, requestCancellation);
```

The token is optional. Filters receive it in `FilterRequest.CancellationToken`.
Mixins and caller blocks can capture the token from their surrounding scope.

```pug
p= await LoadTitleAsync(cancellation)
```

Avoid declaring your own variable or parameter named `cancellation`: where C#
allows shadowing, that declaration hides the invocation token from your code.
Pug.NET does not add a separate name-reservation check. Generated output and filter
checks continue to use the invocation token even if your code shadows this name.

Observed cancellation throws `OperationCanceledException` carrying the invocation
token. Output already written to the stream remains; buffered output is discarded
on cancellation or another render failure.

## Pretty printing

Renderers emit compact markup by default. Set `RenderOptions.PrettyPrint` to indent
nested markup:

```csharp
await greeting(RenderRequest.Empty with { Output = output }, new RenderOptions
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
