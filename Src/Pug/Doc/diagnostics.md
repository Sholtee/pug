# Diagnostics

Public exception types are in `Pug.Exceptions`.

Template errors raise `SourceException` when PUG can identify their source
location. This includes invalid template syntax, include failures, and C# errors
in template expressions or statements. Use its `Diagnostics` collection to
find each error's message, severity, origin, and location. Each `SourceDiagnostic`
has a one-based `SourceLocation` and may include a `SourceDocument` and diagnostic
code.

When an included or inherited source cannot be loaded, use the diagnostic's
message and location to find the failing reference. I/O exceptions while reading
an already opened source can still propagate directly.

PUG continues checking independent content after syntax errors and failed includes
when the remaining structure is usable. For example, a missing include and a
later duplicate element ID can both be reported by one compilation:

```pug
include Missing.pug
div#first#second
```

Recovery does not promise every possible diagnostic. Content whose structure
depends on a damaged construct may be skipped.

A C# error that cannot be traced to a template location raises
`CompilationException` directly. Inspect its `Errors` property for the Roslyn
error diagnostics.

Source documents from C# compiler diagnostics include the template's logical
name, but their physical `FilePath` is not available.
