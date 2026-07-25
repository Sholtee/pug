# PUG

PUG is an early-stage .NET implementation of the Pug template language. Public API documentation will grow with the package.

PUG is inspired by Pug syntax, but it intentionally diverges from PugJS where .NET semantics or simpler syntax fit better. See [known incompatibilities](incompatibilities.md).

Template expressions use C# syntax and must remain on one physical line.

Templates may begin with `using Namespace.Name` directives followed by an optional doctype. The preamble follows `using* -> doctype? -> template body`; blank lines preserve it, while the doctype or first body token closes it. Namespace directives omit the C# semicolon, and `using` is treated as a tag after the preamble.

Mixin declarations use C# method parameter syntax; every nonempty parameter must include its type and name.

Lexing failures
---------------

Malformed source detected during lexing raises `LexerException`. Its `Location` property contains a one-based `SourceLocation` identifying the offending character or the position where a missing element was expected.
