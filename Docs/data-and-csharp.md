# Template data and C#

Pug.NET binds templates directly to .NET models and evaluates C# in interpolation,
code, attributes, and control flow.

## Data scope

Runtime compilation declares its data contract through
`Compile<TModel>(Stream)`, which returns `CompilationResult<TModel>`. On success,
its `RenderDelegate` is an `AsyncRenderDelegate<TModel>`.
Source-generated templates declare the same contract at assembly scope:

```csharp
[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

Template expressions can use public readable instance properties of
`RenderRequest<TModel>.Model` directly by name, with C# type checking. Pug.NET
reads these properties once at the start of each render, so use inexpensive
getters without side effects.

For example, given this public model type:

```csharp
public sealed record PageData(string Title, string UserName);
```

A template compiled for `PageData` uses `Title` and `UserName` directly, without
a `Model.` prefix:

```pug
h1= Title
p Hello, #{UserName}!
```

Rendering with `new PageData("Welcome", "Ada")` and `RenderOptions.Default`
produces:

```html
<h1>Welcome</h1><p>Hello, Ada!</p>
```

These names retain their declared C# types and casing: `UserName` is a `string`,
and `userName` does not refer to that property. Use the C# verbatim spelling
for a property named after a keyword, as in `p= @class`.

An exposed property cannot return by reference (`ref` or `ref readonly`) or
have a ref-like type such as `ReadOnlySpan<char>`.
For example, compiling `p= Length` for `ReadOnlyMemory<char>` fails because
its `Span` property returns `ReadOnlySpan<char>`.

The name `cancellation` provides the current render's cancellation token, also
inside mixins and caller blocks. Avoid shadowing it with your own declarations;
ordinary C# scope rules apply. See [cancellation](rendering.md#cancellation).

## JSON models and dynamic properties

Use [JsonModel](xref:Pug.JsonModel) when a JSON object's schema is known only at
render time. Compile once for `JsonModel`, then supply a new model for each payload:

```csharp
using Pug;
using Pug.Compilation;

TemplateCompiler compiler = new(CompilationOptions.Default);
CompilationResult<JsonModel> result = compiler.CompileText<JsonModel>(
    "p Hello, #{JsonData.Customer.Name}!\np Order #{JsonData.Order.Number}");
JsonModel model = new("{\"Customer\":{\"Name\":\"Ada\"},\"Order\":{\"Number\":42}}");
string html = await result.RenderDelegate!.RenderStringAsync(model, RenderOptions.Default);
// <p>Hello, Ada!</p><p>Order 42</p>
```

Source-generated templates can declare `typeof(JsonModel)` in `PugTemplate`.
Both compilation paths also support properties declared `dynamic` on your own
model types; ordinary typed properties retain C# type checking.

`JsonModel` and template expressions that use `dynamic` are not compatible with
Native AOT because they rely on C# runtime dynamic binding, including JSON value
conversions. This limitation also applies to source-generated templates. For
Native AOT, use [source-generated templates](source-generation.md) with
[statically typed models](#data-scope) and avoid `dynamic` expressions.

For UTF-8 input, pass a readable stream:

```csharp
using Stream json = File.OpenRead("model.json");
JsonModel model = new(json);
```

When writing templates:

- JSON member names are case-sensitive by default at every nesting level.
- The default normalizer adapts property names to C# identifiers. For example, `first-name` becomes `first_name`,
  `123` becomes `_123`, and an empty name becomes `_`. Use `JsonData.@class` for a
  property named `class`. Within each object, names must be unique after normalization
  using the model's case rule.
- Use `JsonData.items.Length` for an array's size, `JsonData.items[0]` for zero-based
  indexing, and `each` to iterate. Objects and arrays are read-only.
- JSON null is `null`; accessing a missing property throws `RuntimeBinderException`.

Pass [JsonModelOptions](xref:Pug.JsonModelOptions) to either the string or stream
constructor to customize a model. Omitting the options or passing `null` uses
`JsonModelOptions.Default`. Set `IgnoreCase = true` to ignore case in member
lookup and string-to-enum conversion. The following naming rule uses the default
case-sensitive comparison, so `Day` and `day` are distinct members.

```csharp
JsonModelOptions options = new()
{
    NameNormalizer = name => name == "day-of-week" ? "Day" : JsonModelOptions.Default.NameNormalizer(name)
};
JsonModel model = new("""{"day-of-week":"Monday","day":1}""", options);
DayOfWeek day = model.JsonData.Day;
int number = model.JsonData.day;
```

The normalizer receives each JSON property name once during construction,
including properties of objects inside arrays. Its return value becomes the
member name for lookup and enumeration. Return a spelling you can use as a C#
identifier when templates need dot access. String values such as `"Monday"`
are passed directly to enum conversion.

Each JSON object is a read-only dictionary. Use `System.Collections.IDictionary`
to look up normalized names or enumerate the members as `DictionaryEntry` values.

```csharp
using System.Collections;

JsonModel model = new("{\"first-name\":\"Ada\",\"count\":42}");
IDictionary members = model.JsonData;
foreach (DictionaryEntry member in members)
    Console.WriteLine($"{member.Key}: {member.Value}");
```

Keys use the adapted names, such as `first_name`. Values retain their dynamic
conversions, and JSON null members are included. Nested objects support the same
enumeration. For LINQ, use `members.Cast<DictionaryEntry>()`. Treat member
order as unspecified.

In templates, bind each value and its normalized name directly:

```pug
each (dynamic Value, string Key) in JsonData
  p #{Key}:#{Value}
```

Use typed locals, explicit casts, or typed `each` loops to convert JSON values:

```csharp
JsonModel model = new("{\"count\":42,\"date\":\"2026-11-16\",\"day\":\"Monday\"}");
int count = model.JsonData.count;
DateTime date = model.JsonData.date;
DayOfWeek day = model.JsonData.day;
object countForApi = (int)model.JsonData.count;
```

Number and date conversions use invariant culture. Enum names follow the model's
`IgnoreCase` setting.
Floating-point-to-integer conversions round rather than truncate. Unsupported
conversions, invalid enum names, malformed scalar text, and values outside the
target type's range fail with `RuntimeBinderException`. Fractional and exponent-form
numbers, and integers outside the `long` range, have `double` precision, so large
or precise values can lose accuracy.

The input must have an object root. Nested arrays and null are allowed.

## C# expressions

PugJS evaluates JavaScript expressions. Pug.NET evaluates C# expressions instead,
so JavaScript-specific syntax, truthiness rules, object literals, and runtime
helpers are not expected to work unchanged.

C# expressions normally end at the next physical line break, even when it
appears inside parentheses, brackets, or braces. Without an explicit
continuation, Pug.NET cannot infer whether an indented line belongs to the C#
condition or describes a nested template node:

```pug
if user
  .IsItAClassOrTheConditionContinuation
  p Welcome
```

Here the condition ends after `user`; Pug.NET interprets the following lines as
template syntax. A backtick immediately followed by an LF or CRLF line break
makes the member-access line part of the condition instead:

```pug
if user `
  .IsItAClassOrTheConditionContinuation
  p Welcome
```

The continuation line's leading whitespace belongs to the C# expression and
does not affect Pug block indentation. The backtick must be the final character
before the line break; intervening spaces disable continuation.

## Reserved generated names

Pug.NET reserves names beginning with `__pug_` for its own use. Choose a different
prefix if your model properties or template variables already use those names.

Runtime compilation configures the prefix through
`CompilationOptions.CodeGeneration.InternalVariableNamePrefix`:

```csharp
CompilationOptions options = new()
{
    CodeGeneration = new CodeGenerationOptions
    {
        InternalVariableNamePrefix = "_custom_"
    }
};
```

Source-generated templates read the equivalent
`PugInternalVariableNamePrefix` MSBuild property:

```xml
<PropertyGroup>
  <PugInternalVariableNamePrefix>_custom_</PugInternalVariableNamePrefix>
</PropertyGroup>
```

Set the runtime prefix before constructing `TemplateCompiler`.
Template-authored C# and data properties must not declare names beginning with
the selected prefix. User-defined names are otherwise preserved, so a template
can use ordinary names such as `output`, `options`, and `htmlWriter`:

```pug
- string output = "Hello"
p= output
```

The special mixin name `block` stays the same regardless of the prefix.

For feature-specific C# syntax, see [code](code.md),
[iteration](iteration.md), and [mixins](mixins.md).
