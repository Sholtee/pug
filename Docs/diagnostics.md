# Diagnostics

Runtime compilation returns `CompilationResult<TModel>`.
Check `IsSuccess` before using `RenderDelegate`. Template and C# errors produce
a failed result with a null renderer; warnings do not prevent success.

Every result contains an immutable `Diagnostics` list in reporting order.
Each `Diagnostic` includes a code, message, and severity, plus an
optional document and one-based template location. C# diagnostics that cannot be
mapped to a template remain in the list with a null location and document.

```csharp
CompilationResult<EmptyModel> result = compiler.CompileText<EmptyModel>("p= MissingValue");

foreach (Diagnostic diagnostic in result.Diagnostics)
    Console.WriteLine($"{diagnostic.Code}: {diagnostic.Message}");

if (result.IsSuccess)
    await result.RenderDelegate(new RenderRequest<EmptyModel> { Model = EmptyModel.Instance, Output = output }, RenderOptions.Default);
```

Use `GetDiagnostics<TModel>`, `GetDiagnosticsText<TModel>`, or `GetDiagnosticsFile<TModel>` to check
streams, template text, or files without emitting or loading a template assembly.
These methods check C# expressions against the specified model type. Use
`EmptyModel` when the template needs no model data:

```csharp
TemplateDiagnostics result = compiler.GetDiagnosticsText<PageData>("h1= Title");
```

These queries report template syntax, dependency resolution, and C# declaration
and binding diagnostics. Diagnostics that arise only during assembly emission
are available only from compilation. Queries expose the diagnostics returned by
C# analysis; compilation exposes those returned by emission. The two diagnostic
lists are not guaranteed to be identical. A successful diagnostic query establishes
that analysis found no errors; it does not test assembly loading or rendering.

Pug.NET continues checking independent content after syntax errors and failed includes
when the remaining structure is usable. For example, a missing include and a
later duplicate element ID can both be reported by one operation:

```pug
include Missing.pug
div#first#second
```

Recovery does not promise every possible diagnostic. Content whose structure
depends on a damaged construct may be skipped. C# analysis is skipped when
template composition or parsing reports errors.

Malformed embedded C# reports Roslyn's original `CSxxxx` identifiers, localized
messages, and severity at the corresponding template locations. All relevant
syntax errors in the parsed fragment are reported; their count and wording
depend on the configured C# parser.

C# warnings are reported by runtime C# analysis or compilation, or by the
consuming compiler for source-generated templates.
Templates rejected before C# compilation do not report C# warnings.

When an included or inherited source cannot be loaded, use the diagnostic's
message and location to find the failing reference. Invalid arguments,
cancellation, I/O errors while reading an already opened source, and assembly
loading or other infrastructure failures still throw ordinary exceptions.

Source documents from C# compiler diagnostics include the template's logical
name, but their physical `FilePath` is not available.

## Diagnostic codes

Use `Code` to identify a diagnostic without depending on its message text. Pug.NET
codes use `PUG0xx` for regular template diagnostics and `PUG9xx` for
source-generator-specific diagnostics. Template diagnostic identifiers are
preserved across runtime compilation, diagnostic queries, and source generation.
Embedded C# syntax and compilation diagnostics keep their original Roslyn codes
matching `CSxxxx`.

```csharp
if (diagnostic.Code == DiagnosticCode.IncludeSourceResolutionFailed.ToCode())
    Console.WriteLine("Check the included file's path.");
```

### Source-generator codes

These codes appear in build diagnostics from [source generation](source-generation.md#build-diagnostics).

| Code | Meaning | Example |
| --- | --- | --- |
| `PUG901` | A source-generator declaration or its resolved template path is invalid. | An export name of `class` is a C# keyword. |
| `PUG902` | The source generator cannot read an entry template from AdditionalFiles. | `Page.pug` is declared as an export but omitted from `AdditionalFiles`. |
| `PUG903` | Source-generator configuration is invalid. | `MSBuildProjectDirectory` is missing or is not an absolute path. |
| `PUG904` | An export name conflicts with another export or its getter. | Two template declarations both export `Page`. |

### Template codes

These codes appear in `Diagnostic.Code` from runtime compilation, diagnostic queries, and as diagnostic IDs in source-generation build output.

| Code | Meaning | Example |
| --- | --- | --- |
| `PUG001` | A required template token is missing or cannot be read. | `?` appears at the start of a template line. |
| `PUG002` | Indentation mixes spaces and tabs. | A line's indentation contains a space followed by a tab. |
| `PUG003` | An outdent does not match an earlier indentation level. | A line outdents from four spaces to two without an enclosing two-space level. |
| `PUG004` | The unsupported `&attributes` syntax is used. | `div&attributes(attrs)`. |
| `PUG005` | An embedded expression is missing its Pug delimiter or has an invalid template boundary. | `p #{value` is missing its closing brace. |
| `PUG006` | An extends declaration is indented beneath another construct. | `extends Base.pug` is indented beneath `div`. |
| `PUG007` | A keyword is missing its required value. | `if` appears without a condition. |
| `PUG008` | Mixin parameters contain unsupported declarations. | `mixin list(ref string item)`. |
| `PUG009` | An each loop has invalid variable declarations. | `each () in items`. |
| `PUG010` | An each loop is missing the in keyword after its variable declarations. | `each (Item item) of items`. |
| `PUG011` | A tag name contains more than one namespace separator. | `svg:path:extra`. |
| `PUG012` | Text contains a lone carriage return. | A text line ends with `\r` instead of `\n` or `\r\n`. |
| `PUG013` | Unbuffered code does not contain any C# statements. | `- // comment only`. |
| `PUG014` | A token is not valid at its position in the template. | `div#first#second` declares two element IDs. |
| `PUG015` | A void element declares content. | `br Text`. |
| `PUG016` | The requested entry template cannot be resolved. | `Missing.pug` is requested as the entry template but is unavailable. |
| `PUG017` | The parent template named by extends cannot be resolved. | `extends Missing.pug` references an unavailable parent. |
| `PUG018` | An included source cannot be resolved. | `include Missing.pug` references an unavailable source. |
| `PUG019` | Template includes or inheritance form a reference cycle. | `A.pug` includes `B.pug`, which includes `A.pug`. |
| `PUG020` | An inherited block declaration names a block absent from the parent. | `block sidebar` targets a name the parent template does not declare. |
| `PUG021` | A block declaration appears where template inheritance is not available. | A standalone template declares `block content` without `extends`. |
| `PUG022` | An included template declares a doctype. | An included template contains `doctype html`. |
| `PUG023` | An extends declaration is repeated or appears outside the template preamble. | `extends Base.pug` appears after `p Hello`. |
| `PUG024` | [Unbuffered C# code](code.md#control-flow-in-unbuffered-code) uses `goto`, or a `break`, `continue` or `return` would leave the snippet. | `- break` targets a Pug `while` loop. |
| `PUG025` | A rendered comment breaks the [comment rules for the document mode](comments.md#comment-text-by-document-mode). | `// menu -- desktop` follows `doctype xml`. |
| `PUG026` | A property in the [template data scope](data-and-csharp.md#data-scope) has a ref-like type or returns by reference. | `ReadOnlyMemory<char>.Span` returns `ReadOnlySpan<char>`, or a getter returns `ref int`. |
| `PUG027` | A block operation would exceed the [inheritance expansion limit](inheritance.md#inheritance-expansion-limit). | Repeated `append content` operations each introduce another `block content`. |
| `PUG028` | Each part of a static tag name must start with a letter or underscore. | The local name in `svg:1path` starts with a digit. |
| `PUG029` | A literal [attribute name](attributes.md#framework-style-names) is invalid in HTML. | The name in `p("data key"="x")` contains a space. |
