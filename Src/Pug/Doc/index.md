# PUG

PUG is an early-stage .NET implementation of the Pug template language. Public API documentation will grow with the package.

PUG is inspired by Pug syntax, but it intentionally diverges from PugJS where .NET semantics or simpler syntax fit better. See [known incompatibilities](incompatibilities.md).

Lexing failures
---------------

Source-located failures derive from `SourceException`. Its `Location` property contains a one-based `SourceLocation` identifying the offending character or the position where a missing element was expected. When the source reader was associated with a `SourceDocument`, the exception's `Document` property identifies that source.

Malformed source detected during lexing raises `LexerException`. Failures encountered while composing included template sources raise `TemplateCompositionException` and retain the underlying resolution failure as their `InnerException`.
