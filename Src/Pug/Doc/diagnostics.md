# Diagnostics

Runtime compilation returns `CompilationResult` or `CompilationResult<TModel>`.
Check `IsSuccess` before using `RenderDelegate`. Template and C# errors produce
a failed result with a null renderer; warnings do not prevent success.

Every result contains an immutable `Diagnostics` list in reporting order.
Each `SourceDiagnostic` includes its message, severity, and optional diagnostic
code, document, and one-based template location. C# diagnostics that cannot be
mapped to a template remain in the list with a null location and document.

```csharp
CompilationResult result = compiler.CompileText("p= MissingValue");

foreach (SourceDiagnostic diagnostic in result.Diagnostics)
    Console.WriteLine($"{diagnostic.Code}: {diagnostic.Message}");

if (result.IsSuccess)
    await result.RenderDelegate(output, new RenderingOptions());
```

Use `GetDiagnostics`, `GetDiagnosticsText`, or `GetDiagnosticsFile` to check
streams, template text, or files without emitting or loading a template assembly.
The generic overloads check C# expressions against the specified model type:

```csharp
TemplateDiagnostics result = compiler.GetDiagnosticsText<PageData>("h1= Title");
```

These queries report template syntax, dependency resolution, and C# declaration
and binding diagnostics. Diagnostics that arise only during assembly emission
are available only from compilation. Queries expose the diagnostics returned by
C# analysis; compilation exposes those returned by emission. The two diagnostic
lists are not guaranteed to be identical. A successful diagnostic query establishes
that analysis found no errors; it does not test assembly loading or rendering.

PUG continues checking independent content after syntax errors and failed includes
when the remaining structure is usable. For example, a missing include and a
later duplicate element ID can both be reported by one operation:

```pug
include Missing.pug
div#first#second
```

Recovery does not promise every possible diagnostic. Content whose structure
depends on a damaged construct may be skipped. C# analysis is skipped when
template composition or parsing reports errors.

When an included or inherited source cannot be loaded, use the diagnostic's
message and location to find the failing reference. Invalid arguments,
cancellation, I/O errors while reading an already opened source, and assembly
loading or other infrastructure failures still throw ordinary exceptions.

Source documents from C# compiler diagnostics include the template's logical
name, but their physical `FilePath` is not available.
