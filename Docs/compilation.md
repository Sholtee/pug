# Runtime compilation

The public runtime compilation API is in `Pug.Compilation`.
`TemplateCompiler` exposes `Compile<TModel>` and `GetDiagnostics<TModel>` for
`TextReader` inputs, which remain open after the call. `TemplateCompilerExtensions`
adds UTF-8 stream, text, and file overloads. Importing `Pug.Compilation` makes
these extension methods available with the same `compiler.CompileText<TModel>(...)`
call syntax.

Compilation returns results containing diagnostics and reusable delegates.
Model properties are bound when the template is compiled, so the model type
is part of the compilation call:

```csharp
using Pug;
using Pug.Compilation;

TemplateCompiler compiler = new(CompilationOptions.Default);
CompilationResult<PageData> page = compiler.CompileFile<PageData>("Views/Page.pug");

if (page.IsSuccess)
    await page.RenderDelegate(new RenderRequest<PageData> { Output = output, Model = data }, RenderOptions.Default);
```

Pass an existing reader directly when your application already owns the source:

```csharp
using System.IO;

using StringReader source = new("h1= Title");
CompilationResult<PageData> page = compiler.Compile<PageData>(source);
```

The compiler reads from the reader's current position and leaves it open.
The stream extensions also leave caller-supplied streams open.

A template that does not use model data uses `EmptyModel` as its model type.
Pass `EmptyModel.Instance` and the output stream in a `RenderRequest<EmptyModel>`,
and the filter and formatting settings in `RenderOptions`.

```csharp
CompilationResult<EmptyModel> greeting = compiler.CompileText<EmptyModel>("h1 Hello");
if (greeting.IsSuccess)
    await greeting.RenderDelegate(new RenderRequest<EmptyModel> { Model = EmptyModel.Instance, Output = output }, RenderOptions.Default);
```

Every `TemplateCompiler` compilation method accepts an optional cancellation
token. Cancelling compilation throws `OperationCanceledException`:

```csharp
using System.Threading;

CompilationResult<PageData> page = compiler.CompileFile<PageData>
(
    "Views/Page.pug",
    cancellationToken
);
```

Template errors return a failed result with a null `RenderDelegate` and `IsSuccess`
set to false.
You may check `Diagnostics` on either success or failure. Warnings do not prevent
compilation.

Use `GetDiagnostics`, `GetDiagnosticsText`, or `GetDiagnosticsFile` to check a
stream, text, or file without producing a renderer. Generic overloads check
against the supplied model type, including C# member and type errors:

```csharp
TemplateDiagnostics diagnostics = compiler.GetDiagnosticsText<PageData>("h1= Title");
```

## Configure compilation

### C# language version

`CompilationOptions.LanguageVersion` selects the C# version for embedded
expressions and statements as well as the renderer Pug.NET generates and compiles
at runtime. Pug.NET requires C# 8.0 or newer.
Assigning an older or unrecognized version throws `ArgumentException` immediately.

```csharp
CompilationOptions options = new() { LanguageVersion = "8.0" };
TemplateCompiler compiler = new(options);
```

The default is `latest`. Version numbers such as `8` and `8.0` and the
case-insensitive names `default`, `latest`, `latestmajor`, and `preview` are
accepted. The bundled compiler determines the versions available above the
minimum. Source-generated templates use the consuming project's C# settings;
that project must also support C# 8.0 or newer.

### Additional assembly references

`CompilationOptions.References` adds assemblies available to inline C#
expressions. It accepts loaded `Assembly` instances, so an application can use
its own assembly-loading mechanism and pass the result to Pug.NET:

```csharp
using System.Reflection;

Assembly templateHelpers = Assembly.LoadFrom("Plugins/TemplateHelpers.dll");

CompilationOptions options = new()
{
    References = [templateHelpers]
};
```

Use `WithReference` or `WithReferences` to append assemblies while preserving
the original options and all other settings:

```csharp
CompilationOptions customized = options.WithReference(typeof(OtherHelpers).Assembly);
CompilationOptions combined = CompilationOptions.Default.WithReferences
(
    templateHelpers,
    typeof(OtherHelpers).Assembly
);
```

Framework references, the model assembly, and assemblies required by generated
code are collected automatically. Additional assemblies must be non-dynamic
and have physical assembly files. Their direct dependencies must also be
loadable.

Each `TemplateCompiler` caches assembly information to reduce setup work across
compilations.

### Access to non-public members

Runtime compilation and diagnostics enforce normal C# accessibility by default.
Set `CompilationOptions.IgnoreAccessibility` to `true` to allow explicit access
to non-public types and members in the compiler's assembly references. For example,
if `PageData.Heading` is an internal static property that returns `"Welcome"`:

```csharp
TemplateCompiler compiler = new(new CompilationOptions { IgnoreAccessibility = true });
CompilationResult<PageData> page = compiler.CompileText<PageData>
(
    "h1= global::Example.Models.PageData.Heading"
);
if (page.IsSuccess)
{
    string html = await page.RenderDelegate.RenderStringAsync(new PageData(), RenderOptions.Default);
    // <h1>Welcome</h1>
}
```

The model type may also be non-public. Bare model variables still come from
public readable instance properties. Source-generated templates follow the
consuming project's accessibility rules.

### Template source loading

`CompilationOptions.SourceFactory` can replace filesystem reads for entry
files, includes, and inherited templates. Supplied source documents retain
absolute paths so relative references resolve consistently.

Each compiler caches included Pug fragments and inherited layouts for reuse
across compilations, including raw and filtered content within those fragments.
Entry templates are read afresh for each compilation.

All referenced sources, including raw and filtered includes and custom factory
results, must remain unchanged for the compiler's lifetime. Create a new
`TemplateCompiler` after changing them.

### Generated identifiers

`CompilationOptions.CodeGeneration.InternalVariableNamePrefix` changes the
prefix reserved for Pug.NET's generated names. Set it before constructing the
`TemplateCompiler`:

```csharp
CompilationOptions options = new()
{
    CodeGeneration = new CodeGenerationOptions
    {
        InternalVariableNamePrefix = "_custom_"
    }
};
TemplateCompiler compiler = new(options);
```

See [reserved generated names](data-and-csharp.md#reserved-generated-names)
for the equivalent source-generation setting and the identifiers that template
authors must avoid.

### Isolated assembly loading

Pug.NET's default assembly loader does not use a dedicated
`System.Runtime.Loader.AssemblyLoadContext`.

Some test runners and plug-in hosts load model types in an isolated context.
In these environments, supply an `IAssemblyLoader` that loads compiled templates
in the model assembly's context and resolves dependencies in the referencing
assembly's context. This keeps the template and application model types
compatible:

```csharp
CompilationOptions options = CompilationOptions.Default with
{
    AssemblyLoader = new AssemblyLoadContextLoader()
};
TemplateCompiler compiler = new(options);
```

The repository test project contains a complete, tested
[AssemblyLoadContext implementation](https://github.com/Sholtee/pug/blob/master/DotNet/Tests/Pug.Tests/TestUtilities/AssemblyLoadContextLoader.cs)
that can be copied into a .NET Core or modern .NET application.

Implement `Load` to load a compiled template assembly and `Resolve` to find a
dependency by assembly identity. `Load` receives the model assembly; `Resolve`
receives the assembly that needs the dependency. Both methods must support
concurrent calls.

## Compilation lifecycle

Compilation is synchronous. The returned delegate keeps the template content
from that compilation; later source changes do not affect it. Reuse the delegate
for subsequent renders. You can invoke it concurrently when its output streams,
model objects, and filters are safe for concurrent use.

Every successful compilation loads a new assembly, even for the same template name. Pug.NET
does not cache compiled renderers, reload templates automatically, or unload
compiled assemblies.

`TemplateCompiler` is thread-safe. Multiple threads can compile templates and
query diagnostics concurrently on the same instance. Give each concurrent call
its own input reader or stream. If you supply a custom `SourceFactory` or
`AssemblyLoader`, it must support concurrent calls.

Runtime compilation requires dynamic code generation and access to model and
assembly metadata. It is not compatible with Native AOT or trimming. Use
[source-generated templates](source-generation.md) instead.

Compiler diagnostics from embedded C# expressions and unbuffered statements
are mapped back to their original Pug locations. See
[diagnostics](diagnostics.md) for the result and diagnostic model.
