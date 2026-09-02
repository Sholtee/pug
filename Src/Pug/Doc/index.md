# PUG

PUG is an early-stage .NET implementation of the Pug template language. Public API documentation will grow with the package.

PUG is inspired by Pug syntax, but it intentionally diverges from PugJS where .NET semantics or simpler syntax fit better. See [known incompatibilities](incompatibilities.md).

Attribute spreads
-----------------

Use `{...expression}` inside an attribute list to expand an attribute object and
escape its values. Use `{!...expression}` only when every expanded value is trusted
and should be written without escaping. Attribute items are applied from left to
right, so explicit values and multiple spreads can override earlier values:

```pug
div({...defaults} class="selected" {!...trustedOverrides})
```

Double braces preserve spread-shaped framework syntax as a valueless attribute
instead of evaluating it as a C# spread. Framework-specific names such as
`@click`, `:prop`, and `#slot` are also emitted as ordinary HTML attributes:

```pug
button({{...props}} @click="submit()" disabled) Submit
```

Valueless attributes use HTML's name-only syntax; no empty or synthesized value
is written.

Filters
-------

`Options<TData>` carries the strongly typed data and case-insensitive filter registry for a render. Register filters before rendering:

```csharp
Options<PageData> options = new(new PageData("Welcome", 1));
options.Filters["markdown"] = RenderMarkdownAsync;
```

Named filters receive their fully interpolated text and evaluated named arguments. A valueless argument is evaluated as Boolean `true`, matching PugJS filter-option semantics. Filters run asynchronously and return trusted markup, which is written without HTML escaping. Invoking an unregistered filter throws `KeyNotFoundException`.

Data scope
----------

Runtime compilation declares its data contract through `Compile<TData>(Stream)`, which returns `RenderDelegate<TData>`. Source-generated templates declare the same contract with `[PugTemplate("Views/Page.pug", DataType = typeof(PageData))]`.

At render entry, each public readable instance property is copied from `Options<TData>.Data` into a local variable with the same name. Template expressions can therefore use those properties directly, similar to JavaScript's `with` keyword but with C# type checking. Template data should be a simple POCO with cheap, side-effect-free property getters.

Source failures
---------------

Source-located failures raise `SourceException`. Its `Location` property contains a one-based `SourceLocation` identifying the offending character or the position where a missing element was expected. When the source reader was associated with a `SourceDocument`, the exception's `Document` property identifies that source.

This includes malformed source detected during lexing, invalid token sequences detected during parsing, and failures encountered while composing included template sources. Missing expected token types use the same `Expected token: ...` diagnostic during lexing and parsing. Source-resolution failures retain their underlying exception as `InnerException`.
