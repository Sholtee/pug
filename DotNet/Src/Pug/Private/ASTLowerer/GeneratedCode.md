# Generated Lowerer Output

This document shows expected C# output for representative PUG constructs.

- `__pug_htmlWriter` is the active `HtmlWriter`.
- `__pug_request` supplies the output stream, model, and cancellation token.
- `__pug_options` supplies the filter registry and formatting.
- `cancellation` is the render invocation's token, available to template C# unless shadowed.
- Attribute examples show only setup and attribute writing. Ellipsis comments mark nested or optional output.
- Internal generated parameters and locals use the configured reserved prefix, which defaults to `__pug_`. The template-visible render token keeps the name `cancellation`. Allocated names shown with `_0` may have different suffixes.
- Template identifiers and data-property names must avoid the selected prefix. The mixin callback keeps its required name, `block`.
- User names stay unchanged; the generator does not check them for reserved-name collisions.

Generated object creation uses explicit types rather than target-typed `new`.
Inline template C# stays as written.

Generated types are fully qualified with `global::`; types in inline C# keep
their source spelling.

Every generated file starts with a warning-disable pragma, before any `using`
directives, to suppress its warnings in the consuming compilation.

```csharp
#pragma warning disable
```

`DocumentLowerer` emits internal `Template_<hash>` holders in `Pug.Generated` for
runtime compilation and source generation, but never the public catalog.
Holders carry generator metadata and are excluded from coverage. Named holders
record their normalized logical source path; anonymous runtime holders omit
`TemplateSourceAttribute`.

```csharp
namespace Pug.Generated
{
    [global::System.CodeDom.Compiler.GeneratedCodeAttribute("Pug.NET", "0.1.0.0")]
    [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute]
    [global::Pug.TemplateSourceAttribute("Views/Page.pug")]
    internal static class Template_5BA3314C86029EA19677A39D75A322C2
    {
        public static async global::System.Threading.Tasks.ValueTask RenderAsync(global::Pug.RenderRequest<global::Example.PageData> __pug_request, global::Pug.RenderOptions __pug_options)
        {
            // lowered renderer
        }
    }
}
```

See [SourceGeneration/GeneratedCode.md](../SourceGeneration/GeneratedCode.md)
for source-generator declarations and public catalog output.

## Usings

Template `using` headers produce no document output. Composition collects distinct
namespaces; the parsed document stores them in ordinal order. Generated C# emits using
directives in that order.

```pug
using System.Linq
using System.Collections.Generic
using System
```

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
```

## Data scope

Runtime compilation specifies the data type in its generic contract:

```csharp
global::Pug.Compilation.CompilationResult<TModel> Compile<TModel>(global::System.IO.Stream source);
```

Templates without model data use `EmptyModel` through the same generic contract.
The caller supplies `EmptyModel.Instance` in a `RenderRequest<EmptyModel>`; no
adapter is needed.

The renderer receives a readonly `RenderRequest<TModel>` struct, so the lowerer knows the model type before
building the syntax tree. See [source-generator input](../SourceGeneration/GeneratedCode.md#template-declaration-and-data-type).

Before creating a writer, the render body rejects a null output stream or model,
including missing fields in a default request. The guards use `== null`. The
model is cast to `object` so the comparison accepts value-type models without an
equality operator and bypasses any overloaded model equality operator.

The render body passes the invocation token to an `HtmlWriter` that writes UTF-8
markup and leaves the output stream open. The render options select formatting.

```csharp
global::System.Threading.CancellationToken cancellation = __pug_request.CancellationToken;
using global::Pug.Runtime.HtmlWriter __pug_htmlWriter = new global::Pug.Runtime.HtmlWriter(__pug_request.Output, cancellation)
{
    Formatting = __pug_options.PrettyPrint
        ? global::System.Xml.Formatting.Indented
        : global::System.Xml.Formatting.None
};
```

Before creating the writer, each public readable instance property is copied to
a statically typed local of the same name. A throwing getter therefore requires
no writer allocation or cleanup. Indexers and static properties are excluded.
Template data should be a simple POCO with cheap, side-effect-free getters.

For a template compiled against `PageData`:

```csharp
public sealed record PageData(string Title, int Count);
```

the render body starts with:

```csharp
if (__pug_request.Output == null)
    throw new global::System.ArgumentNullException("__pug_request.Output");
if ((object)__pug_request.Model == null)
    throw new global::System.ArgumentNullException("__pug_request.Model");
global::System.Threading.CancellationToken cancellation = __pug_request.CancellationToken;
global::System.String Title = __pug_request.Model.Title;
global::System.Int32 Count = __pug_request.Model.Count;
using global::Pug.Runtime.HtmlWriter __pug_htmlWriter = new global::Pug.Runtime.HtmlWriter(__pug_request.Output, cancellation)
{
    Formatting = __pug_options.PrettyPrint
        ? global::System.Xml.Formatting.Indented
        : global::System.Xml.Formatting.None
};
try
{
    // lowered template body
}
catch
{
    __pug_htmlWriter.Abort();
    throw;
}
```

Writer disposal completes successful output and checks cancellation. On a body
failure, `Abort` discards buffered output before disposal and preserves the original
exception. The following construct examples omit this shared scaffolding.

Expressions can use `Title` and `Count` within their lexical scope without a
`Data` qualifier. This gives JavaScript's `with` convenience with normal C# name
and type checking.

Data is a snapshot: each getter runs once at render entry. Later changes to the
data object are not re-read.

## Elements

Elements emit `HtmlWriter` calls in document order. Non-empty bodies become C#
blocks, matching indentation and lexical scope to the element tree. Empty bodies
omit the block.

### Regular element

A regular element emits a start tag and a full end tag.

```pug
div
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
// ...attribute declarations (when any)...
__pug_htmlWriter.WriteFullEndElement();
```

### Dynamic element

A dynamic name is evaluated and converted to text once, when writing the start
tag. Closing the element reuses it.

```pug
#{elementName}
```

```csharp
__pug_htmlWriter.WriteStartElement((elementName).ToString());
// ...attribute declarations (when any)...
__pug_htmlWriter.WriteFullEndElement();
```

### Nested elements

Nested elements open from parent to child and close in reverse order.

```pug
div: span
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    __pug_htmlWriter.WriteStartElement("span");
    __pug_htmlWriter.WriteFullEndElement();
}
__pug_htmlWriter.WriteFullEndElement();
```

### Nested element with a code statement

The body block limits C# locals to that element's child-output scope.

```pug
div
  //- str cannot be accessed outside the div block
  - string str = "PUG"
  span
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    string str = "PUG";
    __pug_htmlWriter.WriteStartElement("span");
    __pug_htmlWriter.WriteFullEndElement();
}
__pug_htmlWriter.WriteFullEndElement();
```

### Self-closing element

A slash-terminated element uses `WriteEndElement` so `HtmlWriter` emits the
empty-element form.

```pug
br/
```

```csharp
__pug_htmlWriter.WriteStartElement("br");
// ...attribute declarations (when any)...
__pug_htmlWriter.WriteEndElement();
```

### Static text content

Literal text is cast to `object?` and passed to `WriteContent`, which escapes
HTML-sensitive characters.

```pug
div Text content
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"Text content" });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Escaped expression

Escaped expressions are cast to `object?` and written through `WriteContent`.

```pug
div= expression
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)expression });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Unescaped expression

Unescaped expressions are cast to `object?` and written through
`WriteTrustedContent`; their values must contain trusted markup.

```pug
div!= expression
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)expression });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Text interpolation

Adjacent literal and interpolated segments sharing an escaping mode use one
writer call. Values are evaluated once, left to right. String literals and
escaped expressions use `WriteContent`; trusted unescaped interpolations use
`WriteTrustedContent`.

```pug
div Text #{expression} and !{trustedMarkup}
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"Text ", (object?)expression, (object?)" and " });
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)trustedMarkup });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Piped text

Piped text emits literal, interpolated, and nested element segments in document
order. The syntax space after `|` is omitted; content whitespace is preserved.
Escaped interpolations use `WriteContent`.

```pug
div
  | Some text #{expression}
  br/
  | Suffix
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"Some text ", (object?)expression });
    __pug_htmlWriter.WriteStartElement("br");
    __pug_htmlWriter.WriteEndElement();
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"Suffix" });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Dotted content

A period after an element puts its indented block in text mode. Common
indentation is removed; internal line breaks are preserved.

```pug
div.
  Some text #{expression}
  Suffix
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"Some text ", (object?)expression, (object?)"\nSuffix" });
}
__pug_htmlWriter.WriteFullEndElement();
```

## Attributes

Each source attribute becomes one `AttributeItem` through `Attribute.Item` or
`Attribute.Spread`. On every supported C# version, the lowerer passes an
explicit `AttributeItem[]` to `WriteAttributes`. The array initializer evaluates
each operand once in source order. The array's type keeps the writer call
statically bound even when a factory takes a dynamic operand. The writer flags
are `AttributeWritingFlags.Terse` in HTML mode and `AttributeWritingFlags.None`
otherwise.

`WriteAttributes` handles runtime attributes:

- Merge `class` and `style`.
- For repeated ordinary names, use the last value and its `MustEscape` setting.
- Write valueless items without adding a value.
- Apply a spread's setting to all its values.

Generated code passes `true` for escaped values and `false` for trusted values.

### Attribute spread

Generated code calls `Attribute.Spread` to adapt the operand to the writer's dictionary contract.
Each spread looks up `class` and `style` separately, in source order. Missing keys
do not block later spreads; names with no contributing items are omitted.
Escaped `{...expression}` passes `true`. Trusted `!{...expression}`
passes `false`.

```pug
div({...attributes})
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(__pug_htmlWriter, global::Pug.Runtime.AttributeWritingFlags.None, new global::Pug.Runtime.AttributeItem[] { global::Pug.Runtime.Attribute.Spread(attributes, true) });
{
    // ...child output...
}
__pug_htmlWriter.WriteFullEndElement();
```

For `!{...attributes}`, the generated call passes `false` to `Attribute.Spread`.

### Quoted attribute names

Quoted names use the same attribute lowering as unquoted names. The surrounding
quotes are removed during tokenization. A quoted spread-shaped name such as
`"{...props}"` is a literal name, so `props` is not evaluated.

For example:

```pug
button("{...props}") Submit
```

The generated call passes only the name to `Attribute.Item`.

```csharp
__pug_htmlWriter.WriteStartElement("button");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(__pug_htmlWriter, global::Pug.Runtime.AttributeWritingFlags.None, new global::Pug.Runtime.AttributeItem[] { global::Pug.Runtime.Attribute.Item("{...props}") });
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"Submit" });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Basic attributes

All element attributes use the same ordered helper call. Class and ID shorthand
values are static and trusted. Valueless attributes pass only the name to
`Attribute.Item`. The `=` operator escapes its value. The parser allows only one
`id` declaration per element, whether shorthand or ordinary, and rejects
duplicates before lowering.

```pug
-
  string[] classes = ["class-2"];
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> styles = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["width"] = "100%" };
  string attrValue = "xyz";

.class-1#identifier(class=classes style=styles attr-1=attrValue disabled)
```

```csharp
string[] classes = ["class-2"];
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> styles = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["width"] = "100%" };
string attrValue = "xyz";

__pug_htmlWriter.WriteStartElement("div");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __pug_htmlWriter,
    global::Pug.Runtime.AttributeWritingFlags.None,
    new global::Pug.Runtime.AttributeItem[]
    {
        global::Pug.Runtime.Attribute.Item("class", "class-1", false),
        global::Pug.Runtime.Attribute.Item("id", "identifier", false),
        global::Pug.Runtime.Attribute.Item("class", classes, true),
        global::Pug.Runtime.Attribute.Item("style", styles, true),
        global::Pug.Runtime.Attribute.Item("attr-1", attrValue, true),
        global::Pug.Runtime.Attribute.Item("disabled")
    });
{
    // ...child output...
}
__pug_htmlWriter.WriteFullEndElement();
```

### Class

Spread values merge with explicit classes in source order.

```pug
-
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["class"] = "class-2" };
  string[] arrayClasses = ["class-3"];
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["class"] = "class-4" };

.class-1({...defaults} class=arrayClasses, !{...overrides})
```

```csharp
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["class"] = "class-2" };
string[] arrayClasses = ["class-3"];
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["class"] = "class-4" };

global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __pug_htmlWriter,
    global::Pug.Runtime.AttributeWritingFlags.None,
    new global::Pug.Runtime.AttributeItem[]
    {
        global::Pug.Runtime.Attribute.Item("class", "class-1", false),
        global::Pug.Runtime.Attribute.Spread(defaults, true),
        global::Pug.Runtime.Attribute.Item("class", arrayClasses, true),
        global::Pug.Runtime.Attribute.Spread(overrides, false)
    });
```

### Style

Spread values merge with explicit styles in source order.

```pug
-
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["style"] = "display: block;" };
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> styles = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["width"] = "100%" };
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["style"] = "position: absolute;" };

div({...defaults} style=styles, !{...overrides})
```

```csharp
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["style"] = "display: block;" };
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> styles = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["width"] = "100%" };
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["style"] = "position: absolute;" };

global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __pug_htmlWriter,
    global::Pug.Runtime.AttributeWritingFlags.None,
    new global::Pug.Runtime.AttributeItem[]
    {
        global::Pug.Runtime.Attribute.Spread(defaults, true),
        global::Pug.Runtime.Attribute.Item("style", styles, true),
        global::Pug.Runtime.Attribute.Spread(overrides, false)
    });
```

### Regular attribute resolution

Ordinary attributes and spreads are evaluated in source order. The last value
wins for repeated names, except `class` and `style`, which merge as above.
Spread keys are known only at runtime, so spread-provided `id` values use this
resolution rather than the parser's single-declaration check.

Written attributes cannot be replaced. Generated code passes `AttributeItem`
values to `WriteAttributes` in source order. Before writing, the helper resolves
repeated names to the last value and its `MustEscape` setting. This also prevents
duplicate HTML attributes from multiple spreads.

```pug
-
  string attrValue = "xyz";
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>()
  {
    ["attr-1"] = "default",
    ["attr-2"] = "base"
  };
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>()
  {
    ["attr-2"] = "override",
    ["attr-3"] = "added"
  };

div({...defaults} attr-1=attrValue, !{...overrides} attr-2!="raw")
```

```csharp
string attrValue = "xyz";
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>()
{
    ["attr-1"] = "default",
    ["attr-2"] = "base"
};
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>()
{
    ["attr-2"] = "override",
    ["attr-3"] = "added"
};

global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __pug_htmlWriter,
    global::Pug.Runtime.AttributeWritingFlags.None,
    new global::Pug.Runtime.AttributeItem[]
    {
        global::Pug.Runtime.Attribute.Spread(defaults, true),
        global::Pug.Runtime.Attribute.Item("attr-1", attrValue, true),
        global::Pug.Runtime.Attribute.Spread(overrides, false),
        global::Pug.Runtime.Attribute.Item("attr-2", "raw", false)
    });
```

### Unescaped regular attribute

The `!=` attribute operator writes values without HTML escaping.

```pug
div(attr-1!=attrValue)
```

```csharp
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(__pug_htmlWriter, global::Pug.Runtime.AttributeWritingFlags.None, new global::Pug.Runtime.AttributeItem[] { global::Pug.Runtime.Attribute.Item("attr-1", attrValue, false) });
```

## Filters

At render time, filters are resolved by name from `__pug_options.Filters`. Generated
code passes body segments and named arguments to `FilterHelpers`.

The helper builds the complete body synchronously. Literal text stays unchanged;
each interpolation is evaluated once, in document order, and converted to text.
Arguments are evaluated once and passed to the filter in source order, including
repeated names. The filter decides how to interpret those entries.

Filter arguments are data, so attribute escaping markers do not change their
values. Valueless arguments become Boolean `true`, matching PugJS.

Filters are asynchronous and return trusted markup, written with `WriteRaw`.
Lookup uses the assigned registry's key comparer. Filter registrations use
ordinal case-sensitive names by default. A missing registry entry throws
`KeyNotFoundException` before any filter output.

```pug
:markdown(flavor="commonmark" sanitize=true)
  # Welcome #{name}
```

```csharp
await global::Pug.Runtime.FilterHelpers.WriteAsync
(
    __pug_htmlWriter,
    __pug_options.Filters,
    "markdown",
    ["# Welcome ", name],
    [
        new global::System.Collections.Generic.KeyValuePair<global::System.String, global::System.Object?>("flavor", "commonmark"),
        new global::System.Collections.Generic.KeyValuePair<global::System.String, global::System.Object?>("sanitize", true)
    ]
);
```

Calls without a body or arguments reuse stable empty values.

```pug
:plain
```

```csharp
await global::Pug.Runtime.FilterHelpers.WriteAsync(__pug_htmlWriter, __pug_options.Filters, "plain");
```

## Statements

These tokens lower directly to body-level C# statements. Mixins and filters have
separate sections. Template composition (`include`, `extends`, and named
inheritance blocks) needs a separate lowering contract and is outside this section.

### Doctype

A doctype writes its parsed name without public or system identifiers.

```pug
doctype html
```

```csharp
__pug_htmlWriter.WriteDocType("html", null, null, null);
```

### Rendered comment

A rendered comment writes the text after `//` unchanged to the document.

```pug
// Rendered comment
```

```csharp
__pug_htmlWriter.WriteComment(" Rendered comment");
```

### Silent comment

A silent comment produces no C# or document output.

```pug
//- Silent comment
```

### each (with key)

PUG declares the value first; `Each<TKey, TValue>` and `KeyValuePair<TKey, TValue>`
take the key type first. `for` aliases `each` and generates the same code.

```pug
each (string value, int key) in expression
  div
```

```csharp
foreach (global::System.Collections.Generic.KeyValuePair<int, string> __pug_entry_0 in global::Pug.Runtime.IEnumerableExtensions.Each<int, string>(expression))
{
    string value = __pug_entry_0.Value;
    int key = __pug_entry_0.Key;

    __pug_htmlWriter.WriteStartElement("div");
    __pug_htmlWriter.WriteFullEndElement();
}
```

### each (without key)

Without a key or index declaration, the helper enumerates source values directly
into the declared variable.

```pug
each (string value) in expression
  div= value
```

```csharp
foreach (string value in global::Pug.Runtime.IEnumerableExtensions.Each<string>(expression))
{
    __pug_htmlWriter.WriteStartElement("div");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)value });
    }
    __pug_htmlWriter.WriteFullEndElement();
}
```

### each / else

An `each` loop renders its `else` block only for an empty source. `foreach`
evaluates the source expression exactly once.

```pug
each (string value) in expression
  div= value
else
  p No values
```

```csharp
global::System.Boolean __pug_hasValues_0 = false;

foreach (string value in global::Pug.Runtime.IEnumerableExtensions.Each<string>(expression))
{
    __pug_hasValues_0 = true;

    __pug_htmlWriter.WriteStartElement("div");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)value });
    }
    __pug_htmlWriter.WriteFullEndElement();
}

if (!__pug_hasValues_0)
{
    __pug_htmlWriter.WriteStartElement("p");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"No values" });
    }
    __pug_htmlWriter.WriteFullEndElement();
}
```

### if / else if / else

Conditionals form one ordinary C# chain, with each PUG body in its matching branch.

```pug
if firstCondition
  div
else if secondCondition
  span
else
  p
```

```csharp
if (firstCondition)
{
    __pug_htmlWriter.WriteStartElement("div");
    __pug_htmlWriter.WriteFullEndElement();
}
else if (secondCondition)
{
    __pug_htmlWriter.WriteStartElement("span");
    __pug_htmlWriter.WriteFullEndElement();
}
else
{
    __pug_htmlWriter.WriteStartElement("p");
    __pug_htmlWriter.WriteFullEndElement();
}
```

### unless

The lexer negates `unless` expressions; the parser emits an ordinary C# `if`.

```pug
unless condition
  div
```

```csharp
if (!(condition))
{
    __pug_htmlWriter.WriteStartElement("div");
    __pug_htmlWriter.WriteFullEndElement();
}
```

### while

A `while` token becomes a C# loop containing the nested PUG output.

```pug
while condition
  div
```

```csharp
while (condition)
{
    __pug_htmlWriter.WriteStartElement("div");
    __pug_htmlWriter.WriteFullEndElement();
}
```

### case

Each switch section has its own block, keeping `when` and `default` declarations
from leaking or conflicting across branches. A branch without a body falls through
to the next section. A single statement can follow a colon instead of an indented body.

```pug
case role
  when Role.Owner
  when Role.Admin: p Administrator
  default: p Guest
  when Role.User: p User
```

```csharp
switch (role)
{
    case Role.Owner:
    case Role.Admin:
    {
        __pug_htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"Administrator" });
        }
        __pug_htmlWriter.WriteFullEndElement();
        break;
    }

    case Role.User:
    {
        __pug_htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"User" });
        }
        __pug_htmlWriter.WriteFullEndElement();
        break;
    }

    default:
    {
        __pug_htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"Guest" });
        }
        __pug_htmlWriter.WriteFullEndElement();
        break;
    }
}
```

### Inline unbuffered code

The parser inserts lexer-parsed C# statements without a wrapper; the surrounding
PUG block sets their scope. The physical line ending supplies an inline statement's
final semicolon.

```pug
- int count = 0
- count++
```

```csharp
int count = 0;
count++;
```

### Block unbuffered code

Unbuffered blocks emit the lexer's parsed statement list. Unlike inline code,
they require normal C# semicolons in PUG source.

```pug
-
  int count = 0;
  count++;
```

```csharp
int count = 0;
count++;
```

## Mixins

Mixins become non-static async local functions, allowing capture of `__pug_htmlWriter`
and surrounding render state. Parameters are by-value, without attributes or modifiers.

The parser rejects `block` as a parameter name. Every generated signature ends
with an optional `MixinBlock`, so no analysis of `block` usage is needed. Its default
value means no indented caller content; otherwise it wraps the caller-block callback.
Calls use the named `block` argument, allowing omitted optional parameters and
reordered named arguments. Mixins and caller blocks capture `cancellation` from
the containing renderer when template code uses it; no extra parameter is emitted.
User declarations may shadow that name according to normal C# scope rules.

### Declaration and call

A mixin declaration produces no output. Calls await its local function to keep
asynchronous expressions in document order. This call has no indented content,
so it omits the optional block argument.

```pug
mixin mixinName(string param_1, int param_2)
  div= param_1

+mixinName("value", 42)
```

```csharp
async global::System.Threading.Tasks.ValueTask mixinName(string param_1, int param_2, global::Pug.Runtime.MixinBlock block = default)
{
    __pug_htmlWriter.WriteStartElement("div");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)param_1 });
    }
    __pug_htmlWriter.WriteFullEndElement();
}

await mixinName("value", 42);
```

### Caller block and availability

Indented caller content becomes an async callback in the final `MixinBlock`
argument, which defaults to empty when no content is supplied. It converts to
Boolean to test availability; awaiting `block` invokes the callback directly.

Every mixin accepts caller content. A mixin that never uses `block` ignores the
value. Its callback never runs, so the content produces no output.

```pug
mixin wrapper(string title)
  article
    h2= title
    if block
      block
    else
      p No content

+wrapper("Empty")
+wrapper("Details")
  p= await GetBodyAsync()
```

```csharp
async global::System.Threading.Tasks.ValueTask wrapper(string title, global::Pug.Runtime.MixinBlock block = default)
{
    __pug_htmlWriter.WriteStartElement("article");
    {
        __pug_htmlWriter.WriteStartElement("h2");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)title });
        }
        __pug_htmlWriter.WriteFullEndElement();

        if (block)
        {
            await block;
        }
        else
        {
            __pug_htmlWriter.WriteStartElement("p");
            {
                global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)"No content" });
            }
            __pug_htmlWriter.WriteFullEndElement();
        }
    }
    __pug_htmlWriter.WriteFullEndElement();
}

await wrapper("Empty");

await wrapper(
    "Details",
    block: new global::Pug.Runtime.MixinBlock(async () =>
    {
        __pug_htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)await GetBodyAsync() });
        }
        __pug_htmlWriter.WriteFullEndElement();
    }));
```

