# Filters

`RenderOptions.Filters` defaults to an empty registry. Use `WithFilter` to
register one filter or `WithFilters` to register several. Both create a copy with
its own registry. Filter names use ordinal case-sensitive matching by default.
You can reuse that options record across renders.

```csharp
RenderOptions options = RenderOptions.Default.WithFilter
(
    "markdown",
    request => RenderMarkdownAsync(request.Content, request.CancellationToken)
);
```

`WithFilters` accepts an `IReadOnlyCollection<KeyValuePair<string, AsyncFilterDelegate>>`,
including a dictionary, or individual pairs through its `params` parameter:

```csharp
RenderOptions options = RenderOptions.Default
    .WithFilters
    (
        new KeyValuePair<string, AsyncFilterDelegate>("markdown", RenderMarkdownAsync),
        new KeyValuePair<string, AsyncFilterDelegate>("highlight", HighlightAsync)
    );
options = options.WithFilter("markdown", CustomMarkdownAsync);
```

Use `WithFilterNameComparer(StringComparer.OrdinalIgnoreCase)` to let a template
invoke the same filter as either `:markdown` or `:Markdown`.

```csharp
RenderOptions options = RenderOptions.Default
    .WithFilterNameComparer(StringComparer.OrdinalIgnoreCase)
    .WithFilter("markdown", RenderMarkdownAsync);
```

`WithFilterNameComparer` also works on an existing registry. It copies the
entries using the new comparer. When names compare equal, the copy keeps the
first spelling and the last implementation in enumeration order.
Subsequent `WithFilter` and `WithFilters` calls use the
same comparer and apply supplied entries in order.

## Filter providers

[![Pug.Tooling.Common on NuGet](https://img.shields.io/nuget/v/Pug.Tooling.Common?label=Pug.Tooling.Common)](https://www.nuget.org/packages/Pug.Tooling.Common)

To share filters with the CLI or IPC host, add the `Pug.Tooling.Common` NuGet
package and import `Pug.Tooling.Common`. Implement `IFilterProvider` to group
filters in a reusable registry. Call `WithFilterProvider(provider)` to register
an existing instance, or pass its type to construct one for each registration.

```csharp
RenderOptions options = RenderOptions.Default
    .WithFilterProvider(typeof(TextFilters));
```

The type must be a public, concrete, non-generic class with a public parameterless
constructor. The CLI and IPC host load providers in a managed .NET process.

Register an instance when the application supplies constructor arguments or
manages the provider's lifetime. Activation by type or assembly-qualified name
uses reflection.

## Filter execution

Pug.NET filters run during rendering. Pug interpolations containing C# expressions
and named arguments are evaluated before invocation; a valueless argument
becomes Boolean `true`. Repeated argument names are allowed, including in
filtered includes. All entries are passed to the filter in source order; the
filter implementation decides whether to accept, combine, or reject duplicates.

Register an `AsyncFilterDelegate` that returns `ValueTask<string>`. Filters run
asynchronously and return trusted markup, which is written without
HTML escaping. Filters are responsible for handling untrusted input safely.
Invoking an unregistered filter throws `KeyNotFoundException`.

Filters receive one `FilterRequest`. Its `CancellationToken` property carries the render's token.
`request.Content` contains the complete filter body, and `request.Arguments` is an
`IReadOnlyList<KeyValuePair<string, object?>>` of evaluated arguments in source
order. An empty filter body yields an empty string, and omitted arguments yield an
empty list. `FilterRequest` is a `readonly struct`.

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
