# Generated Lowerer Output

This document records the C# code that the lowerer is expected to generate for
representative PUG constructs. `__htmlWriter` is the active `HtmlWriter`, and
`__options` is the active `Options<TData>` instance containing the template data
and filter registry. Attribute examples show only the setup and
attribute-writing portion of the generated element code. Ellipsis comments mark
where nested or optional output is inserted. Generated implementation parameters
and local variables use the reserved `__` prefix. Names ending in `_0` are
allocated by the lowerer; the actual suffix may differ. Template identifiers and
data-property names must avoid the `__` prefix. The mixin callback parameter
retains its required name, `block`. User-defined names are preserved, and the
generator does not scan them for collisions with reserved names.

Syntax constructed by the lowerer uses explicit object-creation types rather
than target-typed `new`. Inline C# supplied by the template is preserved as
written.

Type syntax created by the lowerer is fully qualified through the `global::`
alias. This qualification applies only to generated syntax; types inside
inline C# retain their source spelling.

At the very beginning of every generated source file, before any `using`
directives, the generator emits a pragma that disables compiler warnings. This
prevents warnings from the generated source from surfacing when it is embedded
in a consuming compilation.

```csharp
#pragma warning disable
```

Every generated `Template_<hash>` implementation holder is internal and declared in the
`Pug.Generated` namespace. `DocumentLowerer` emits this implementation for both runtime
compilation and source generation; it never emits the public catalog. Generated holders are
excluded from code coverage and carry generator metadata. A named holder also records its
normalized logical source path; an anonymous runtime holder omits `TemplateSourceAttribute`.

```csharp
namespace Pug.Generated
{
    [global::System.CodeDom.Compiler.GeneratedCodeAttribute("Pug", "0.1.0.0")]
    [global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute]
    [global::Pug.TemplateSourceAttribute("Views/Page.pug")]
    internal static class Template_5BA3314C86029EA19677A39D75A322C2
    {
        public static async global::System.Threading.Tasks.ValueTask RenderAsync(global::System.IO.Stream __output, global::Pug.Options<global::Example.PageData> __options)
        {
            // lowered renderer
        }
    }
}
```

The source-generator declaration and public catalog output are documented in
[SourceGeneration/GeneratedCode.md](../SourceGeneration/GeneratedCode.md).

## Usings

Template `using` headers produce no document output. The composed template
collects distinct namespaces, the parsed document stores them in ordinal order,
and the generated C# compilation unit emits ordinary using directives in that
order.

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

Runtime compilation makes the data type explicit in its generic contract:

```csharp
global::Pug.RenderDelegate<TData> Compile<TData>(global::System.IO.Stream source);
```

Model-free compilation uses the same generated contract with `System.Object` as an
internal placeholder type. The public non-generic renderer wraps that callback and
supplies the placeholder while preserving the caller's non-generic render options.

The resulting renderer receives `Options<TData>`, so the lowerer knows the data
type before generating its syntax tree. The source-generator input is documented
in [SourceGeneration/GeneratedCode.md](../SourceGeneration/GeneratedCode.md#template-declaration-and-data-type).

At the very beginning of the render body, generated code creates an `HtmlWriter`
that emits UTF-8 markup without taking ownership of the output stream:

```csharp
using global::Pug.Runtime.HtmlWriter __htmlWriter = new global::Pug.Runtime.HtmlWriter(__output);
```

Before mixin declarations or template statements, generated code then copies
each public readable instance property into a statically typed local with the
same name. Indexers and static properties are excluded. Template data is
expected to be a simple POCO with cheap, side-effect-free property getters.

For a template compiled against `PageData`:

```csharp
public sealed record PageData(string Title, int Count);
```

the render body starts with:

```csharp
using global::Pug.Runtime.HtmlWriter __htmlWriter = new global::Pug.Runtime.HtmlWriter(__output);
global::System.String Title = __options.Data.Title;
global::System.Int32 Count = __options.Data.Count;
```

Template expressions can consequently refer to `Title` and `Count` anywhere in
their lexical scope without qualifying them through `Data`. This provides the
convenience of JavaScript's `with` keyword while retaining normal C# name and
type checking. 
The declarations also give data snapshot semantics: each property getter
executes once at render entry, and later changes to the data object are not
re-read.

## Elements

Element tokens emit `HtmlWriter` calls in document order. Every non-empty
element body is emitted as a C# block so generated indentation and lexical
scope mirror the element tree; empty bodies omit that block.

### Regular element

A regular element is emitted as a start tag followed by a full end tag.

```pug
div
```

```csharp
__htmlWriter.WriteStartElement("div");
// ...attribute declarations (when any)...
__htmlWriter.WriteFullEndElement();
```

### Dynamic element

A dynamic element name is evaluated and converted to text when the start tag is
written. Closing the element does not evaluate the name again.

```pug
#{elementName}
```

```csharp
__htmlWriter.WriteStartElement((elementName).ToString());
// ...attribute declarations (when any)...
__htmlWriter.WriteFullEndElement();
```

### Nested elements

Nested elements are opened from parent to child and closed in reverse order.

```pug
div: span
```

```csharp
__htmlWriter.WriteStartElement("div");
{
    __htmlWriter.WriteStartElement("span");
    __htmlWriter.WriteFullEndElement();
}
__htmlWriter.WriteFullEndElement();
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
__htmlWriter.WriteStartElement("div");
{
    string str = "PUG";
    __htmlWriter.WriteStartElement("span");
    __htmlWriter.WriteFullEndElement();
}
__htmlWriter.WriteFullEndElement();
```

### Self-closing element

A slash-terminated element uses `WriteEndElement`, allowing `HtmlWriter` to emit
the empty-element form.

```pug
br/
```

```csharp
__htmlWriter.WriteStartElement("br");
// ...attribute declarations (when any)...
__htmlWriter.WriteEndElement();
```

### Static text content

Literal text is converted to `object?` and passed to `WriteContent`, ensuring
that HTML-sensitive characters are escaped.

```pug
div Text content
```

```csharp
__htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"Text content");
}
__htmlWriter.WriteFullEndElement();
```

### Escaped expression

An escaped rendered expression is converted to `object?` and written through
`WriteContent`.

```pug
div= expression
```

```csharp
__htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)expression);
}
__htmlWriter.WriteFullEndElement();
```

### Unescaped expression

An unescaped rendered expression is converted to `object?` and written through
`WriteTrustedContent`; its value must therefore contain trusted markup.

```pug
div!= expression
```

```csharp
__htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__htmlWriter, (object?)expression);
}
__htmlWriter.WriteFullEndElement();
```

### Text interpolation

Adjacent literal and interpolated segments with the same escaping mode are
emitted through one writer call. Values are evaluated once from left to right.
String literals and escaped expressions use `WriteContent`; unescaped
interpolations containing trusted markup use `WriteTrustedContent`.

```pug
div Text #{expression} and !{trustedMarkup}
```

```csharp
__htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"Text ", (object?)expression, (object?)" and ");
    global::Pug.Runtime.HtmlWriterExtensions.WriteTrustedContent(__htmlWriter, (object?)trustedMarkup);
}
__htmlWriter.WriteFullEndElement();
```

### Piped text

Piped text emits its literal, interpolated, and nested element segments in
document order. The space separating `|` from its content is syntax and is not
emitted; whitespace within the content is preserved. Escaped interpolations use
`WriteContent`.

```pug
div
  | Some text #{expression}
  br/
  | Suffix
```

```csharp
__htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"Some text ", (object?)expression);
    __htmlWriter.WriteStartElement("br");
    __htmlWriter.WriteEndElement();
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"Suffix");
}
__htmlWriter.WriteFullEndElement();
```

### Dotted content

A period after an element switches its indented content block to text mode.
Common indentation is removed and line breaks within the block are preserved.

```pug
div.
  Some text #{expression}
  Suffix
```

```csharp
__htmlWriter.WriteStartElement("div");
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"Some text ", (object?)expression, (object?)"\nSuffix");
}
__htmlWriter.WriteFullEndElement();
```

## Attributes

Every source attribute becomes one `AttributeItem`. An item contains either a
valueless name, an explicit name and value, or an `IDictionary` spread together
with its `MustEscape` setting. Constructor arguments are evaluated once from
left to right before `WriteAttributes` executes, so generated code needs no
evaluation locals.

`WriteAttributes` owns all runtime attribute behavior. It merges `class` and
`style`, resolves later ordinary values over earlier values with the same name,
and uses the winning item's `MustEscape` setting. Valueless items are written
without synthesizing a value. A spread's setting applies to every value it
contributes. The default constructor setting escapes values; generated code
passes `false` only for trusted values.

### Attribute spread

Each spread contributes a separate `class` lookup and a separate `style` lookup
at its position in the source attribute list. A missing key does not stop later
spreads from contributing their values, and the helper omits `class` or `style`
when no item supplies that name. An escaped `{...expression}` spread uses the
default `MustEscape` setting. An unescaped `{!...expression}` spread passes
`false`.

```pug
div({...attributes})
```

```csharp
__htmlWriter.WriteStartElement("div");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(__htmlWriter, new global::Pug.Runtime.AttributeItem(attributes));
{
    // ...child output...
}
__htmlWriter.WriteFullEndElement();
```

For `{!...attributes}`, the generated call is
`global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(__htmlWriter, new global::Pug.Runtime.AttributeItem(attributes, false));`.

### Escaped attribute spread

A doubled-brace escaped spread-shaped attribute, such as `{{...expression}}` or
`{{!...expression}}`, is not an attribute spread. It emits the inner
`{...expression}` or `{!...expression}` text as a valueless attribute name and
does not emit or evaluate an attribute value.

For example, a framework expression can be passed through without treating it
as C#:

```pug
button({{...props}}) Submit
```

The generated item uses the valueless constructor:

```csharp
__htmlWriter.WriteStartElement("button");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(__htmlWriter, new global::Pug.Runtime.AttributeItem("{...props}"));
{
    global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"Submit");
}
__htmlWriter.WriteFullEndElement();
```

### Basic attributes

All element attributes use the same ordered helper call. Class and ID shorthand
values are static trusted values, while valueless attributes use the name-only
constructor; the default `=` operator escapes its value. An element may declare
`id` only once, through either shorthand or an ordinary attribute; the parser
rejects a second declaration before lowering.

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

__htmlWriter.WriteStartElement("div");
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __htmlWriter,
    new global::Pug.Runtime.AttributeItem("class", "class-1", false),
    new global::Pug.Runtime.AttributeItem("id", "identifier", false),
    new global::Pug.Runtime.AttributeItem("class", classes),
    new global::Pug.Runtime.AttributeItem("style", styles),
    new global::Pug.Runtime.AttributeItem("attr-1", attrValue),
    new global::Pug.Runtime.AttributeItem("disabled"));
{
    // ...child output...
}
__htmlWriter.WriteFullEndElement();
```

### Class

Values supplied through attribute spreads are merged with explicitly declared
classes in source order.

```pug
-
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["class"] = "class-2" };
  string[] arrayClasses = ["class-3"];
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["class"] = "class-4" };

.class-1({...defaults} class=arrayClasses {!...overrides})
```

```csharp
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["class"] = "class-2" };
string[] arrayClasses = ["class-3"];
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["class"] = "class-4" };

global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __htmlWriter,
    new global::Pug.Runtime.AttributeItem("class", "class-1", false),
    new global::Pug.Runtime.AttributeItem(defaults),
    new global::Pug.Runtime.AttributeItem("class", arrayClasses),
    new global::Pug.Runtime.AttributeItem(overrides, false));
```

### Style

Values supplied through attribute spreads are merged with explicitly declared
styles in source order.

```pug
-
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["style"] = "display: block;" };
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> styles = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["width"] = "100%" };
  global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["style"] = "position: absolute;" };

div({...defaults} style=styles {!...overrides})
```

```csharp
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> defaults = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["style"] = "display: block;" };
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> styles = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["width"] = "100%" };
global::System.Collections.Generic.Dictionary<global::System.String, global::System.String> overrides = new global::System.Collections.Generic.Dictionary<global::System.String, global::System.String>() { ["style"] = "position: absolute;" };

global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(
    __htmlWriter,
    new global::Pug.Runtime.AttributeItem(defaults),
    new global::Pug.Runtime.AttributeItem("style", styles),
    new global::Pug.Runtime.AttributeItem(overrides, false));
```

### Regular attribute resolution

Ordinary attributes and spreads are evaluated in source order. A later value
takes precedence when a name is repeated; `class` and `style` are exceptions
whose values are merged as shown above. Spread keys are known only at runtime,
so an `id` supplied by a spread participates in this resolution instead of the
parser's single-declaration check.

The writer cannot replace an attribute after writing it. Generated code
therefore passes `AttributeItem` values to `WriteAttributes` in source order.
The helper resolves all repeated names before it writes anything, retaining
only the last value and the `MustEscape` setting belonging to that winning
item. This also prevents multiple spreads containing the same name from
producing duplicate HTML attributes.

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

div({...defaults} attr-1=attrValue {!...overrides} attr-2!="raw")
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
    __htmlWriter,
    new global::Pug.Runtime.AttributeItem(defaults),
    new global::Pug.Runtime.AttributeItem("attr-1", attrValue),
    new global::Pug.Runtime.AttributeItem(overrides, false),
    new global::Pug.Runtime.AttributeItem("attr-2", "raw", false));
```

### Unescaped regular attribute

The `!=` attribute operator writes the value without HTML escaping.

```pug
div(attr-1!=attrValue)
```

```csharp
global::Pug.Runtime.HtmlWriterExtensions.WriteAttributes(__htmlWriter, new global::Pug.Runtime.AttributeItem("attr-1", attrValue, false));
```

## Filters

A filter is resolved by name from `__options.Filters` at render time. Generated
code passes the filter body segments and named arguments to `FilterHelpers`.
The helper builds the complete body synchronously: literal text is appended
unchanged, and each interpolation is evaluated once in document order and
converted to text. Argument expressions are evaluated once in source order;
repeated names retain the last value. Attribute escaping markers do not alter
argument values because filter arguments are data rather than document
attributes. Valueless arguments are passed to the filter as Boolean `true`,
matching PugJS.

Filters are asynchronous and return trusted markup. Their result is therefore
written with `WriteRaw`. A missing registry entry throws `KeyNotFoundException`
before any filter output is written. Filter names are case-insensitive.

```pug
:markdown(flavor="commonmark" sanitize=true)
  # Welcome #{name}
```

```csharp
await global::Pug.Runtime.FilterHelpers.WriteAsync
(
    __htmlWriter,
    __options.Filters,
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
await global::Pug.Runtime.FilterHelpers.WriteAsync(__htmlWriter, __options.Filters, "plain");
```

## Statements

This section covers tokens that lower directly to body-level C# statements.
Mixins and filters are covered separately. Other template composition
(`include`, `extends`, and named inheritance blocks) requires a separate
lowering contract and is outside this section.

### Doctype

A doctype declaration writes its parsed name without a public or system
identifier.

```pug
doctype html
```

```csharp
__htmlWriter.WriteDocType("html", null, null, null);
```

### Rendered comment

A rendered comment preserves the text following its `//` marker and writes it
to the output document.

```pug
// Rendered comment
```

```csharp
__htmlWriter.WriteComment(" Rendered comment");
```

### Silent comment

A silent comment produces neither generated C# nor document output.

```pug
//- Silent comment
```

### each (with key)

The value declaration comes first in PUG, but `Each<TKey, TValue>` and
`KeyValuePair<TKey, TValue>` take the key type first. `for` is an alias for
`each` and generates the same code.

```pug
each (string value, int key) in expression
  div
```

```csharp
foreach (global::System.Collections.Generic.KeyValuePair<int, string> __entry_0 in global::Pug.Runtime.IEnumerableExtensions.Each<int, string>(expression))
{
    string value = __entry_0.Value;
    int key = __entry_0.Key;

    __htmlWriter.WriteStartElement("div");
    __htmlWriter.WriteFullEndElement();
}
```

### each (without key)

When no key or index is declared, the helper enumerates only source values and
binds each one directly to the declared variable.

```pug
each (string value) in expression
  div= value
```

```csharp
foreach (string value in global::Pug.Runtime.IEnumerableExtensions.Each<string>(expression))
{
    __htmlWriter.WriteStartElement("div");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)value);
    }
    __htmlWriter.WriteFullEndElement();
}
```

### each / else

An `else` block attached to `each` is rendered only when the source contains no
items. The source expression is still evaluated exactly once by `foreach`.

```pug
each (string value) in expression
  div= value
else
  p No values
```

```csharp
global::System.Boolean __hasValues_0 = false;

foreach (string value in global::Pug.Runtime.IEnumerableExtensions.Each<string>(expression))
{
    __hasValues_0 = true;

    __htmlWriter.WriteStartElement("div");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)value);
    }
    __htmlWriter.WriteFullEndElement();
}

if (!__hasValues_0)
{
    __htmlWriter.WriteStartElement("p");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"No values");
    }
    __htmlWriter.WriteFullEndElement();
}
```

### if / else if / else

Conditional tokens form one ordinary C# conditional chain, with each PUG body
emitted inside the corresponding branch.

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
    __htmlWriter.WriteStartElement("div");
    __htmlWriter.WriteFullEndElement();
}
else if (secondCondition)
{
    __htmlWriter.WriteStartElement("span");
    __htmlWriter.WriteFullEndElement();
}
else
{
    __htmlWriter.WriteStartElement("p");
    __htmlWriter.WriteFullEndElement();
}
```

### unless

The lexer normalizes `unless` to a negated expression, so the parser emits an
ordinary C# `if` statement.

```pug
unless condition
  div
```

```csharp
if (!(condition))
{
    __htmlWriter.WriteStartElement("div");
    __htmlWriter.WriteFullEndElement();
}
```

### while

A `while` token becomes a C# loop whose body contains the nested PUG output.

```pug
while condition
  div
```

```csharp
while (condition)
{
    __htmlWriter.WriteStartElement("div");
    __htmlWriter.WriteFullEndElement();
}
```

### case

Each switch section gets its own block so declarations in one `when` or
`default` branch cannot leak into or conflict with another branch. A branch
without a body falls through to the next section. A single statement may be
expanded after a colon instead of placing it in an indented body.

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
        __htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"Administrator");
        }
        __htmlWriter.WriteFullEndElement();
        break;
    }

    case Role.User:
    {
        __htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"User");
        }
        __htmlWriter.WriteFullEndElement();
        break;
    }

    default:
    {
        __htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"Guest");
        }
        __htmlWriter.WriteFullEndElement();
        break;
    }
}
```

### Inline unbuffered code

The lexer supplies parsed C# statements. The parser inserts them without an
additional wrapper; the surrounding PUG block determines their scope. For an
inline statement, the physical line ending acts as the final semicolon.

```pug
- int count = 0
- count++
```

```csharp
int count = 0;
count++;
```

### Block unbuffered code

An unbuffered code block is emitted as the statement list parsed by the lexer.
Unlike inline code, normal C# semicolons are required in the PUG source.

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

Mixin declarations become non-static async local functions so their bodies can
capture `__htmlWriter` and the surrounding render state. Mixin parameters are
ordinary by-value parameters without attributes or modifiers. The parameter
name `block` is reserved and rejected while parsing because every generated
signature ends with an optional `MixinBlock` value, avoiding the need to
analyze whether the mixin body uses the special `block` keyword. A default
value represents a call without indented content; otherwise the value wraps
the caller-block callback. Calls pass this value as the named `block` argument,
so omitted optional parameters and reordered named arguments remain valid.

### Declaration and call

A mixin declaration produces no output by itself. Invoking the mixin awaits its
local function so asynchronous expressions complete in document order. The call
omits the optional block argument because it has no indented content.

```pug
mixin mixinName(string param_1, int param_2)
  div= param_1

+mixinName("value", 42)
```

```csharp
async global::System.Threading.Tasks.ValueTask mixinName(string param_1, int param_2, global::Pug.Runtime.MixinBlock block = default)
{
    __htmlWriter.WriteStartElement("div");
    {
        global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)param_1);
    }
    __htmlWriter.WriteFullEndElement();
}

await mixinName("value", 42);
```

### Caller block and availability

Indented content on a mixin call becomes an async callback wrapped in the final
`MixinBlock` argument. That argument defaults to an empty value when the call has
no indented content. The value converts to Boolean so mixins can test
caller-block availability, and it is awaitable so rendering `block` invokes the
wrapped callback directly. Attaching caller content is valid for every mixin. A
mixin that does not use `block` simply ignores the value, so the callback is not
invoked and its caller content produces no output.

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
    __htmlWriter.WriteStartElement("article");
    {
        __htmlWriter.WriteStartElement("h2");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)title);
        }
        __htmlWriter.WriteFullEndElement();

        if (block)
        {
            await block;
        }
        else
        {
            __htmlWriter.WriteStartElement("p");
            {
                global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)"No content");
            }
            __htmlWriter.WriteFullEndElement();
        }
    }
    __htmlWriter.WriteFullEndElement();
}

await wrapper("Empty");

await wrapper(
    "Details",
    block: new global::Pug.Runtime.MixinBlock(async () =>
    {
        __htmlWriter.WriteStartElement("p");
        {
            global::Pug.Runtime.HtmlWriterExtensions.WriteContent(__htmlWriter, (object?)await GetBodyAsync());
        }
        __htmlWriter.WriteFullEndElement();
    }));
```

