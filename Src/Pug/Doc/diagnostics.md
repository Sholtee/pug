# Diagnostics

Public exception types are in `Pug.Exceptions`.

Source-located failures raise `SourceException`. Its `Diagnostics` collection
contains `SourceDiagnostic` values with a message, severity, one-based
`SourceLocation`, optional `SourceDocument`, and optional diagnostic code. This
includes malformed source detected during lexing, invalid token sequences
detected during parsing, failures encountered while composing included template
sources, and C# compiler errors mapped to Pug expressions or statements.

Source-resolution failures retain their underlying exception as
`InnerException`. Mapped compiler failures retain a `CompilationException` as
their inner exception so advanced consumers can inspect the original Roslyn
diagnostics.

A C# compilation failure outside mapped template source raises
`CompilationException` directly. Its `Errors` property exposes the individual
Roslyn error diagnostics.

Compiler-produced source documents retain the logical mapped name; their
physical `FilePath` is not available.
