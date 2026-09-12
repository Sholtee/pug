# PUG

PUG is an early-stage .NET implementation of the Pug template language. Public API documentation will grow with the package.

PUG is inspired by Pug syntax, but it intentionally diverges from PugJS where .NET semantics or simpler syntax fit better. See [known incompatibilities](incompatibilities.md).

Runtime compilation
-------------------

The public runtime compilation API is in `Pug.Compilation`. `TemplateCompiler` compiles files, UTF-8 streams, and template text into reusable delegates. Model properties are bound when the template is compiled, so the model type is part of the compilation call:

```csharp
using Pug;
using Pug.Compilation;

TemplateCompiler compiler = new(CompilationOptions.Default);
RenderDelegate<PageData> page = compiler.CompileFile<PageData>("Views/Page.pug");

await page(output, new Options<PageData>(data));
```

A template that does not use model data can be compiled without a type argument. Its renderer accepts non-generic `Options` containing the filter registry:

```csharp
RenderDelegate greeting = compiler.CompileText("h1 Hello");
await greeting(output, new Options());
```

`CompilationOptions.References` adds assemblies available to inline C# expressions. `CompilationOptions.SourceFactory` can replace filesystem reads for entry files, includes, and inherited templates; supplied source documents retain absolute paths so relative references resolve consistently.

`CompilationOptions.CodeGeneration.InternalVariableNamePrefix` changes the prefix reserved for parameters and locals in runtime-generated C#. The default is `__pug_`, and `TemplateCompiler` snapshots the value when it is constructed:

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

Source-generated templates read the equivalent `PugInternalVariableNamePrefix` MSBuild property:

```xml
<PropertyGroup>
  <PugInternalVariableNamePrefix>_custom_</PugInternalVariableNamePrefix>
</PropertyGroup>
```

Template-authored C# and data properties must not declare names beginning with the selected prefix.

Compilation is synchronous and captures a snapshot of the complete template. The resulting delegate can be reused and invoked concurrently when its output streams, model objects, and filters are safe for concurrent use. The compiler does not cache, reload, or unload compiled templates. Runtime compilation requires dynamic code generation and is not compatible with Native AOT.

Generated renderers are loaded into the same runtime assembly-load context as their model type, so strongly typed delegates remain compatible when the model comes from a plug-in or test context.

Compiler diagnostics from embedded C# expressions and unbuffered statements are mapped back to their original Pug locations. Mapped failures raise `Pug.Exceptions.SourceException` and expose source-oriented diagnostics. A C# compilation failure outside mapped template source raises `CompilationException`; its `Errors` property exposes the individual Roslyn error diagnostics.

Render formatting
-----------------

Renderers emit compact markup by default. Set `Options.PrettyPrint` to indent nested markup:

```csharp
await greeting(output, new Options
{
    PrettyPrint = true
});
```

Pretty printing may introduce significant whitespace between elements. Trusted markup written by filters or other raw-output constructs is emitted unchanged rather than reformatted.

Document-sensitive markup
-------------------------

Element closing and Boolean attributes follow PugJS document modes. `doctype html`, or a static
root `html` element when no doctype is declared, selects terse HTML. Other doctypes use non-terse
markup, while an XML declaration selects XML behavior:

Custom declarations are emitted verbatim; for example, `doctype custom stuff` renders
`<!DOCTYPE custom stuff>`.

| Construct | HTML | Non-terse | XML |
| --- | --- | --- | --- |
| `img` | `<img>` | `<img/>` | `<img></img>` |
| `img/` | `<img/>` | `<img/>` | `<img/>` |
| `input(disabled)` | `<input disabled>` | `<input disabled="disabled"/>` | `<input disabled="disabled"></input>` |

The PugJS void-element names are recognized exactly in non-XML modes. Dynamic tag names are never
classified as void automatically. An implicit void element cannot contain meaningful nested content;
whitespace-only literal text is ignored, while other content produces a source diagnostic.

Boolean attribute values supplied explicitly or through a spread use the same rules as valueless
attributes. `true` emits the attribute, mirrored to `name="name"` outside terse HTML; `false` and
`null` omit it.

Attribute spreads
-----------------

Use `{...expression}` inside an attribute list to expand an attribute object and
escape its values. Use `{!...expression}` only when every expanded value is trusted
and should be written without escaping. Attribute items are applied from left to
right, so explicit values and multiple spreads can override earlier values:

```pug
div({...defaults} class="selected" {!...trustedOverrides})
```

Double braces preserve spread-shaped framework syntax as a valueless attribute
instead of evaluating it as a C# spread. Framework-specific names such as
`@click`, `:prop`, and `#slot` are also emitted as ordinary HTML attributes:

```pug
button({{...props}} @click="submit()" disabled) Submit
```

Valueless attributes are Boolean attributes. Terse HTML uses the name-only syntax;
non-terse and XML output mirror the name as the value.

Escaping
--------

Template-authored literal text is trusted and preserves HTML markup and entities exactly. Evaluated
`=` and `#{...}` values are HTML-escaped by default; use `!=` or `!{...}` only for trusted HTML.
Evaluated attribute values follow the same distinction between `=` and `!=`.
This follows the official Pug [plain-text rules](https://pugjs.org/language/plain-text.html), which
explicitly allow literal HTML in template-authored inline and block text.

Filters
-------

`Options` and `Options<TData>` carry the case-insensitive filter registry for a render; the generic form also carries strongly typed data. Register filters before rendering:

```csharp
Options<PageData> options = new(new PageData("Welcome", 1));
options.Filters["markdown"] = RenderMarkdownAsync;
```

Unlike [PugJS filters](https://pugjs.org/language/filters.html), which run at compile time and receive
`#{variable}` literally, filters here evaluate Pug interpolations containing C# expressions before
invocation.
Named arguments are also evaluated; a valueless argument becomes Boolean `true`.

Filters run asynchronously and return trusted markup, which is written without HTML escaping.
Filters are responsible for handling untrusted input safely. Invoking an unregistered filter throws
`KeyNotFoundException`.

A filtered include supplies an external file's literal, unescaped text to the same registered filter:

```pug
article
  include:markdown article.md
  include:markdown(breaks=true) another-article.md
```

Files are opened through `CompilationOptions.SourceFactory`.

Data scope
----------

Runtime compilation declares its data contract through `Compile<TData>(Stream)`, which returns `RenderDelegate<TData>`. Source-generated templates declare the same contract at assembly scope:

```csharp
[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

The exported member name must be a non-empty C# identifier.

At render entry, each public readable instance property is copied from `Options<TData>.Data` into a local variable with the same name. Template expressions can therefore use those properties directly, similar to JavaScript's `with` keyword but with C# type checking. Template data should be a simple POCO with cheap, side-effect-free property getters.

Generated renderer parameters and local variables use the configured reserved prefix. With the default `__pug_`,
these names include `__pug_output`, `__pug_options`, `__pug_htmlWriter`, and `__pug_entry_0`. Avoid names beginning with the selected
prefix in template identifiers and data-property names. User-defined names are preserved,
so a template can use ordinary names such as `output`, `options`, and `htmlWriter`:

```pug
- string output = "Hello"
p= output
```

The mixin callback parameter retains its required name, `block`. The prefix is a
naming convention; the generator does not scan user code for collisions with
reserved names.

Source-generated catalogs
-------------------------

Declare template files as additional compiler inputs so the generator can resolve entry templates, includes, and extensions without filesystem discovery:

```xml
<ItemGroup>
  <AdditionalFiles Include="Views/**/*.pug" />
</ItemGroup>
```

Each valid declaration emits an internal implementation in `Pug.Generated` and a cached, strongly typed property on the public assembly-scoped catalog:

```csharp
await Pug.Templates.Page(output, new Options<PageData>(data));
```

Generated implementation holders and the aggregate `Pug.Templates` catalog are marked with
`GeneratedCodeAttribute` and `ExcludeFromCodeCoverageAttribute`. Each named implementation holder
also carries `TemplateSourceAttribute`, whose `Path` identifies the normalized logical template
source. Catalog properties remain free of source metadata.

Export names must be unique non-keyword C# identifiers, and the data type must be public because it appears in the public property signature. Paths are normalized before matching and identity hashing. Duplicate normalized path/data-type declarations and incompatible source declarations of `Pug.Templates` are reported as generator diagnostics.

Different referenced template assemblies can each define `Pug.Templates`. When a consumer references more than one, assign C# reference aliases and select the intended catalog with `extern alias`:

```csharp
extern alias emails;

await emails::Pug.Templates.Welcome(output, options);
```

The generated path uses closed generic delegates and direct method groups; it performs no reflection, runtime discovery, dynamic loading, or dynamic code generation and is suitable for trimming and Native AOT. Catalog initialization is deferred until the static catalog is used. Runtime Roslyn compilation remains a separate dynamic-code path and is not Native-AOT compatible.

Generated renderer scaffolding supports C# 8.0 and later. Embedded C# expressions and statements are preserved as authored, so templates that use newer C# features require the corresponding consuming language version.

Source failures
---------------

Public exception types are in `Pug.Exceptions`. Source-located failures raise `SourceException`. Its `Diagnostics` collection contains `SourceDiagnostic` values with a message, severity, one-based `SourceLocation`, optional `SourceDocument`, and optional diagnostic code. This includes malformed source detected during lexing, invalid token sequences detected during parsing, failures encountered while composing included template sources, and C# compiler errors mapped to Pug expressions.

Source-resolution failures retain their underlying exception as `InnerException`. Mapped compiler failures retain a `CompilationException` as their inner exception so advanced consumers can inspect the original Roslyn diagnostics. Compiler-produced source documents retain the logical mapped name; their physical `FilePath` is not available.
