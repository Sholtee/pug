# PUG

PUG is an early-stage .NET implementation of the Pug template language. Public API documentation will grow with the package.

PUG is inspired by Pug syntax, but it intentionally diverges from PugJS where .NET semantics or simpler syntax fit better. See [known incompatibilities](incompatibilities.md).

Attribute spreads
-----------------

Use `@spread(expression)` inside an attribute list to expand an attribute object. Attribute items are applied from left to right, so explicit values and multiple spreads can override earlier values:

```pug
div(@spread(defaults) class="selected" @spread(overrides))
```

Source failures
---------------

Source-located failures raise `SourceException`. Its `Location` property contains a one-based `SourceLocation` identifying the offending character or the position where a missing element was expected. When the source reader was associated with a `SourceDocument`, the exception's `Document` property identifies that source.

This includes malformed source detected during lexing, invalid token sequences detected during parsing, and failures encountered while composing included template sources. Missing expected token types use the same `Expected token: ...` diagnostic during lexing and parsing. Source-resolution failures retain their underlying exception as `InnerException`.
