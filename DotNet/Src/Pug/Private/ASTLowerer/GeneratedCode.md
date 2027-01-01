# Generated Lowerer Output

Each example pairs a Pug construct with the C# it generates. Variables such
as `name` and `condition` are assumed to be in scope. The examples use the
default `__pug_` prefix and adjust whitespace for readability. Only the
[source mapping examples](#source-mapping) show `#line` directives.

## Template class

The generated file for `Views/Page.pug` with model `Example.PageData` contains
an internal static class with a [`RenderAsync` method](#render-method).

```csharp
#pragma warning disable
#nullable restore

namespace Pug.Generated
{
    [global::System.CodeDom.Compiler.GeneratedCodeAttribute("Pug.NET", "1.0.0.0")]
    [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute]
    [global::Pug.TemplateSourceAttribute("Views/Page.pug")]
    internal static class Template_E5FF89691EFF4E7ED51D7951BA59698EAFA4BDDC353356C5444A4967B69BABE1
    {
        public static async global::System.Threading.Tasks.ValueTask RenderAsync(
            global::Pug.RenderRequest<global::Example.PageData> __pug_request,
            global::Pug.RenderOptions __pug_options)
        {
            // Render body
        }
    }
}
```

Anonymous runtime templates have a GUID suffix and omit `TemplateSourceAttribute`.
For template declarations and the public catalog, see
[Source Generator Output](../SourceGeneration/GeneratedCode.md).

## Render method

See [Data scope](#data-scope) for the locals and
[Escaped expression](#escaped-expression) for an example of the template output.

```csharp
// A default request bypasses the property setters.
if (__pug_request.Output == null)
    throw new global::System.ArgumentNullException("__pug_request.Output");
if ((object)__pug_request.Model == null)
    throw new global::System.ArgumentNullException("__pug_request.Model");

// Data scope

using global::Pug.Runtime.HtmlWriter __pug_htmlWriter = new global::Pug.Runtime.HtmlWriter(
    __pug_request.Output, cancellation)
{
    Formatting = __pug_options.PrettyPrint ? global::System.Xml.Formatting.Indented : global::System.Xml.Formatting.None
};

try
{
    // Escaped expression
}
catch
{
    // Discard buffered output before disposing the writer.
    __pug_htmlWriter.Abort();
    throw;
}
```

## Usings

The generated file merges `using` directives from the template and any
included partials. Each namespace appears once, in ordinal order, before
`namespace Pug.Generated`.

```pug
using System.Linq
using System.Collections.Generic
using System
using System.Linq
```

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
```

## Data scope

```csharp
public sealed record PageData(string Title, int Count);
```

`RenderAsync` declares `cancellation` for every template. It reads each selected
model property once into a local whose type C# infers from the property access.
The lowerer rejects ref-like properties even when the target C# version allows
ref-like locals in async methods.

```csharp
global::System.Threading.CancellationToken cancellation = __pug_request.CancellationToken;
var Title = __pug_request.Model.Title;
var Count = __pug_request.Model.Count;
```

### Dynamic properties

```csharp
using System.Collections.Generic;

public sealed record Details(dynamic Data, object StaticData, IReadOnlyList<dynamic> Items);
```

C# infers `dynamic` for `Data`, `object` for `StaticData` and
`IReadOnlyList<dynamic>` for `Items`.

```csharp
var Data = __pug_request.Model.Data;
var StaticData = __pug_request.Model.StaticData;
var Items = __pug_request.Model.Items;
```

### JsonData scope

`Pug.JsonModel` adds one model local. JSON keys remain under `JsonData`,
as in `JsonData.Customer.Name`.

```csharp
var JsonData = __pug_request.Model.JsonData;
```

## Source mapping

`#line` maps embedded C# back to its position in the original Pug file.
`#line default` ends the mapping and `#line hidden` hides the generated code
that follows. Template code uses the compiler's warning settings and nullable
context. Generated code keeps warnings disabled.

### Output expression

In an [escaped expression](#escaped-expression), the offset `10` maps
conversion errors on the generated `(object?)(` prefix to the whole
expression. A second mapping restores warnings and preserves the column
of each token in the expression.

```pug
p= firstMissing
```

```csharp
#line (1, 4) - (1, 16) 10 "Outputs.pug"
(object?)(
#pragma warning restore
#line (1, 4) - (1, 16) "Outputs.pug"
firstMissing
#line default
#line hidden
#pragma warning disable
)
```

### Unbuffered statement

An inline statement starts after `- ` and needs no offset. An indented
block shares one mapping so that `#pragma warning` applies across statements
and `#warning` directives retain their template locations.

```pug
- _ = firstMissing;
```

```csharp
#pragma warning restore
#line (1, 3) - (1, 20) "Statements.pug"
_ = firstMissing;
#line default
#line hidden
#pragma warning disable
```

## Elements

A nonempty element body forms a C# block between `WriteStartElement` and
`WriteFullEndElement`.

### Regular element

```pug
div
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
__pug_htmlWriter.WriteFullEndElement();
```

### Dynamic element

Only `WriteStartElement` takes the name expression.

```pug
#{elementName}
```

```csharp
__pug_htmlWriter.WriteStartElement((elementName).ToString());
__pug_htmlWriter.WriteFullEndElement();
```

### Nested elements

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

```pug
div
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

A trailing slash generates `WriteEmptyElement(false)`. In HTML mode, a void
element without a slash, such as `br`, generates `WriteEmptyElement(true)`.

```pug
br/
```

```csharp
__pug_htmlWriter.WriteStartElement("br");
__pug_htmlWriter.WriteEmptyElement(false);
```

### Static text content

The `object[]` passed to `WriteTrustedContent` contains the literal cast to `object?`.

```pug
div Text content
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("Text content") });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Escaped expression

```pug
div= expression
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(expression) });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Unescaped expression

```pug
div!= expression
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)(expression) });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Text interpolation

`#{...}` generates a `WriteContent` call. Here the adjacent literal `" and "`
and `!{trustedMarkup}` share a `WriteTrustedContent` call.

```pug
div Text #{expression} and !{trustedMarkup}
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("Text ") });
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(expression) });
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)(" and "), (object?)(trustedMarkup) });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Tag interpolation

`#[...]` places the nested element's writer calls between the surrounding
text writes. [Tag interpolation in filters](#tag-interpolation-in-filters)
wraps those calls in an async lambda.

```pug
p Welcome #[strong #{name}]!
```

```csharp
__pug_htmlWriter.WriteStartElement("p");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("Welcome ") });
    __pug_htmlWriter.WriteStartElement("strong");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(name) });
    }
    __pug_htmlWriter.WriteFullEndElement();
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("!") });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Piped text

```pug
div
  | Some text #{expression}
  br/
  | Suffix
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("Some text ") });
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(expression) });
    __pug_htmlWriter.WriteStartElement("br");
    __pug_htmlWriter.WriteEmptyElement(false);
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("Suffix") });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Dotted content

The generated string literals include the indentation and line break.
For `#[...]` in dotted content, see [Tag interpolation](#tag-interpolation).

```pug
div.
  Some text #{expression}
  Suffix
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("  Some text ") });
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(expression) });
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("\n  Suffix") });
}
__pug_htmlWriter.WriteFullEndElement();
```

## Attributes

`WriteAttributes` takes an `AttributeItem[]` with one entry per attribute or
spread in template order. The flags are `AttributeWritingFlags.Terse` in
HTML mode and `AttributeWritingFlags.None` otherwise.

### Basic attributes

Class and ID shorthand pass `false` as the last argument to `Attribute.Item`.
Attributes with `=` pass `true`. Valueless attributes pass only the name.

```pug
.class-1#identifier(class=classes style=styles attr-1=attrValue disabled)
```

```csharp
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
__pug_htmlWriter.WriteFullEndElement();
```

### Attribute spread

The last argument to `Attribute.Spread` is `true` for `@attributes=defaults` and
`false` for `@attributes!=overrides`.

```pug
div(@attributes=defaults attr-1=attrValue @attributes!=overrides attr-2!="raw")
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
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
__pug_htmlWriter.WriteFullEndElement();
```

### Quoted attribute names

A quoted name such as `"@attributes"` appears as a string literal in
`Attribute.Item`.

```pug
button("@attributes") Submit
```

```csharp
__pug_htmlWriter.WriteStartElement("button");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __pug_htmlWriter,
    global::Pug.Runtime.AttributeWritingFlags.None,
    new global::Pug.Runtime.AttributeItem[]
    {
        global::Pug.Runtime.Attribute.Item("@attributes")
    });
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("Submit") });
}
__pug_htmlWriter.WriteFullEndElement();
```

### Class

```pug
.class-1(@attributes=defaults class=arrayClasses @attributes!=overrides)
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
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
__pug_htmlWriter.WriteFullEndElement();
```

### Style

```pug
div(@attributes=defaults style=styles @attributes!=overrides)
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __pug_htmlWriter,
    global::Pug.Runtime.AttributeWritingFlags.None,
    new global::Pug.Runtime.AttributeItem[]
    {
        global::Pug.Runtime.Attribute.Spread(defaults, true),
        global::Pug.Runtime.Attribute.Item("style", styles, true),
        global::Pug.Runtime.Attribute.Spread(overrides, false)
    });
__pug_htmlWriter.WriteFullEndElement();
```

### Unescaped regular attribute

The `!=` operator passes `false` as the last argument to `Attribute.Item`.

```pug
div(attr-1!=attrValue)
```

```csharp
__pug_htmlWriter.WriteStartElement("div");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __pug_htmlWriter,
    global::Pug.Runtime.AttributeWritingFlags.None,
    new global::Pug.Runtime.AttributeItem[]
    {
        global::Pug.Runtime.Attribute.Item("attr-1", attrValue, false)
    });
__pug_htmlWriter.WriteFullEndElement();
```

## Filters

A filter generates an awaited `FilterHelpers.WriteAsync` call. The first
three arguments are the writer, the filter registry, and the filter name.

### Filter text and arguments

The fourth argument is an `object[]` of body segments. The fifth is a
`KeyValuePair<string, object>[]` of named arguments. When only one array
has entries, the call uses `Array.Empty<T>()` for the other.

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
    new global::System.Object[] { "  # Welcome ", name },
    new global::System.Collections.Generic.KeyValuePair<global::System.String, global::System.Object>[]
    {
        new global::System.Collections.Generic.KeyValuePair<global::System.String, global::System.Object>("flavor", "commonmark"),
        new global::System.Collections.Generic.KeyValuePair<global::System.String, global::System.Object>("sanitize", true)
    }
);
```

### Tag interpolation in filters

Each `#[...]` becomes an awaited `FilterHelpers.RenderAsync` call in the
body array. Its async lambda contains the element's writer calls.

```pug
:markdown
  # Welcome #[strong #{name}]!
```

```csharp
await global::Pug.Runtime.FilterHelpers.WriteAsync
(
    __pug_htmlWriter,
    __pug_options.Filters,
    "markdown",
    new global::System.Object[]
    {
        "  # Welcome ",
        await global::Pug.Runtime.FilterHelpers.RenderAsync
        (
            async __pug_htmlWriter =>
            {
                __pug_htmlWriter.WriteStartElement("strong");
                {
                    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(name) });
                }
                __pug_htmlWriter.WriteFullEndElement();
            },
            __pug_options,
            __pug_request.CancellationToken
        ),
        "!"
    },
    global::System.Array.Empty<global::System.Collections.Generic.KeyValuePair<global::System.String, global::System.Object>>()
);
```

### Empty filter

A filter without a body or arguments uses the three-argument overload.

```pug
:plain
```

```csharp
await global::Pug.Runtime.FilterHelpers.WriteAsync(__pug_htmlWriter, __pug_options.Filters, "plain");
```

## Statements

### Doctype

`doctype html` generates a `WriteDocType` call. `doctype xml` and custom
declarations generate `WriteRaw` calls.

```pug
doctype html
```

```csharp
__pug_htmlWriter.WriteDocType("html", null, null, null);
```

### Rendered comment

HTML mode uses `WriteHtmlComment` for all rendered comments. It preserves double
and trailing hyphens and the indentation of surrounding elements.

```pug
doctype html
// menu -- desktop
```

```csharp
__pug_htmlWriter.WriteDocType("html", null, null, null);
__pug_htmlWriter.WriteHtmlComment(" menu -- desktop");
```

XML and non-terse modes use `WriteComment`.

```pug
// Rendered comment
```

```csharp
__pug_htmlWriter.WriteComment(" Rendered comment");
```

### Silent comment

A silent comment generates no C#.

```pug
//- Silent comment
```

### each (with key)

Pug declares the value first. `Each<TKey, TValue>` takes the key type first.
The generic arguments carry the type mappings and the local variables carry
the name mappings. Each declared type appears once, even when the collection
is dynamic. `for` aliases `each` and generates the same code.

```pug
each (string value, int key) in expression
  div
```

```csharp
foreach (var __pug_entry_0 in new global::Pug.Runtime.EachSource(expression).Each<int, string>())
{
    var value = __pug_entry_0.Value;
    var key = __pug_entry_0.Key;

    __pug_htmlWriter.WriteStartElement("div");
    __pug_htmlWriter.WriteFullEndElement();
}
```

### each (without key)

Without a key, `value` is the `foreach` variable.

```pug
each (string value) in expression
  div= value
```

```csharp
foreach (var value in new global::Pug.Runtime.EachSource(expression).Each<string>())
{
    __pug_htmlWriter.WriteStartElement("div");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(value) });
    }
    __pug_htmlWriter.WriteFullEndElement();
}
```

### each / else

The `foreach` body sets `__pug_hasValues_0` to `true`. The `else` block
follows the loop as `if (!__pug_hasValues_0)`.

```pug
each (string value) in expression
  div= value
else
  p No values
```

```csharp
global::System.Boolean __pug_hasValues_0 = false;

foreach (var value in new global::Pug.Runtime.EachSource(expression).Each<string>())
{
    __pug_hasValues_0 = true;

    __pug_htmlWriter.WriteStartElement("div");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(value) });
    }
    __pug_htmlWriter.WriteFullEndElement();
}

if (!__pug_hasValues_0)
{
    __pug_htmlWriter.WriteStartElement("p");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("No values") });
    }
    __pug_htmlWriter.WriteFullEndElement();
}
```

### if / else if / else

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

`unless` generates an `if` with the condition wrapped in `!(...)`.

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

`Role.Owner` and `Role.Admin` share a `switch` section. Each section has its
own block ending in `break`. The `default` section appears last.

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
            global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("Administrator") });
        }
        __pug_htmlWriter.WriteFullEndElement();
        break;
    }

    case Role.User:
    {
        __pug_htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("User") });
        }
        __pug_htmlWriter.WriteFullEndElement();
        break;
    }

    default:
    {
        __pug_htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("Guest") });
        }
        __pug_htmlWriter.WriteFullEndElement();
        break;
    }
}
```

### Inline unbuffered code

The C# statements appear directly in the enclosing block, with semicolons.

```pug
- int count = 0
- count++
```

```csharp
int count = 0;
count++;
```

### Block unbuffered code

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

Each mixin becomes an `async` local function returning `ValueTask`. Its last
parameter is always `MixinBlock block = default`.

### Declaration and call

The call uses `await` and omits the `block` argument when there is no caller content.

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
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(param_1) });
    }
    __pug_htmlWriter.WriteFullEndElement();
}

await mixinName("value", 42);
```

### Caller block and availability

Indented caller content becomes an async lambda in the named `block` argument.
Inside the mixin, `if block` becomes `if (block)` and `block` becomes `await block;`.

```pug
mixin wrapper(string title)
  article
    h2= title
    if block
      hr/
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
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(title) });
        }
        __pug_htmlWriter.WriteFullEndElement();

        if (block)
        {
            __pug_htmlWriter.WriteStartElement("hr");
            __pug_htmlWriter.WriteEmptyElement(false);
            await block;
        }
        else
        {
            __pug_htmlWriter.WriteStartElement("p");
            {
                global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__pug_htmlWriter, new global::System.Object[] { (object?)("No content") });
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
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__pug_htmlWriter, new global::System.Object[] { (object?)(await GetBodyAsync()) });
        }
        __pug_htmlWriter.WriteFullEndElement();
    }));
```
