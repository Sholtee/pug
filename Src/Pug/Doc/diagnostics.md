# Diagnostics

Public exception types are in `Pug.Exceptions`.

Template errors raise `SourceException` when PUG can identify their source
location. This includes invalid template syntax, include failures, and C# errors
in template expressions or statements. Use its `Diagnostics` collection to
find each error's message, severity, and location. Each `SourceDiagnostic` has a
one-based `SourceLocation` and may include a `SourceDocument` and diagnostic code.

When an included or inherited source cannot be loaded, use the diagnostic's
message and location to find the failing reference.

After a syntax error found while reading a template, PUG can continue checking
its includes and inherited layout when their structure remains usable. One
compilation can therefore report errors from several sources. Any error still
prevents compilation.

If a template uses `block` outside template inheritance, PUG reports that error
before trying its includes, even when an `include` appears earlier in the file.

A C# error that cannot be traced to a template location raises
`CompilationException` directly. Inspect its `Errors` property for the Roslyn
error diagnostics.

Source documents from C# compiler diagnostics include the template's logical
name, but their physical `FilePath` is not available.
