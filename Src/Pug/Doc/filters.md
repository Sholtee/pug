# Filters

`RenderingOptions` and `RenderingOptions<TModel>` carry an immutable,
case-insensitive filter registry for a render. The generic form also carries a
strongly typed model.
Create a modified options record to register filters before rendering:

```csharp
RenderingOptions<PageData> options = new()
{
    Model = new PageData("Welcome", 1)
};
options = options.WithFilter("markdown", RenderMarkdownAsync);
```

PugJS filters run at compile time and receive their blocks as literal text, so
`#{variable}` is not evaluated and dynamic content or options are unsupported.
PUG filters run during rendering. Pug interpolations containing C# expressions
and named arguments are evaluated before invocation; a valueless argument
becomes Boolean `true`. Repeated argument names are allowed, including in
filtered includes. All entries are passed to the filter in source order; the
filter implementation decides whether to accept, combine, or reject duplicates.

Register an `AsyncFilterDelegate` that returns `ValueTask<string>`. Filters run
asynchronously and return trusted markup, which is written without
HTML escaping. Filters are responsible for handling untrusted input safely.
Invoking an unregistered filter throws `KeyNotFoundException`.

Filters receive a `FilterRequest` and the current render's cancellation token.
`request.Content` contains the complete filter body, and `request.Arguments` is an
`IReadOnlyList<KeyValuePair<string, object?>>` of evaluated arguments in source
order. Both are empty when omitted.

## Filtered includes

A filtered include supplies an external file's literal, unescaped text to the
registered filter:

```pug
article
  include:markdown article.md
  include:markdown(breaks=true) another-article.md
```

Filtered includes remain literal rather than evaluating their own Pug
interpolations. Files are opened through `CompilationOptions.SourceFactory`.
