# Diagnostics

Public exception types are in `Pug.Exceptions`.

Template errors raise `SourceException` when PUG can identify their source
location. This includes invalid template syntax, include failures, and C# errors
in template expressions or statements. Use its `Diagnostics` collection to
find each error's message, severity, and location. Each `SourceDiagnostic` has a
one-based `SourceLocation` and may include a `SourceDocument` and diagnostic code.

When a source cannot be loaded, inspect `InnerException` for the underlying
cause. For C# errors, the inner `CompilationException` provides the original
Roslyn diagnostics.

A C# error that cannot be traced to a template location raises
`CompilationException` directly. Inspect its `Errors` property for the Roslyn
error diagnostics.

Source documents from C# compiler diagnostics include the template's logical
name, but their physical `FilePath` is not available.
