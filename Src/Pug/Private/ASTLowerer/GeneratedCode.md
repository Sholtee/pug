# Generated Parser Output

This document records the C# code that the parser is expected to generate for
representative PUG constructs. `xmlWriter` is the active `XmlWriter`, and
`options` is the active `Options<TData>` instance containing the template data
and filter registry. Attribute examples show only the setup and
attribute-writing portion of the generated element code. Ellipsis comments mark
where nested or optional output is inserted. Names ending in `_0` represent
collision-free parser-generated names; the actual suffix may differ.

At the very beginning of every generated source file, before any `using`
directives, the generator emits a pragma that disables compiler warnings. This
prevents warnings from the generated source from surfacing when it is embedded
in a consuming compilation.

```csharp
#pragma warning disable
```

## Usings

Template `using` headers produce no document output. The composed template
collects distinct namespaces in first-discovery order, and the generated C#
compilation unit emits them as ordinary using directives in that order.

```pug
using System
using System.Collections.Generic
using System.Linq
```

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
```

## Data scope

Runtime compilation makes the data type explicit in its generic contract:

```csharp
RenderDelegate<TData> Compile<TData>(Stream source);
```

The resulting renderer receives `Options<TData>`, so the lowerer knows the data
type before generating its syntax tree. Source generation receives the same
information through the template attribute:

```csharp
[PugTemplate("Views/Page.pug", DataType = typeof(PageData))]
public partial class PageTemplate;
```

In that case the generated render method is concrete rather than generic:

```csharp
public static ValueTask RenderAsync(Stream stream, Options<PageData> options);
```

At the very beginning of the render body, before mixin declarations or template
statements, generated code copies each referenced public readable instance
property into a statically typed local with the same name. Indexers and static
properties are excluded.

For a template compiled against `PageData`:

```csharp
public sealed record PageData(string Title, int Count);
```

the render body starts with:

```csharp
string Title = options.Data.Title;
int Count = options.Data.Count;
```

Template expressions can consequently refer to `Title` and `Count` anywhere in
their lexical scope without qualifying them through `Data`. This provides the
convenience of JavaScript's `with` keyword while retaining normal C# name and
type checking. 
The declarations also give data snapshot semantics: each referenced property
getter executes once at render entry, and later changes to the data object are
not re-read.

## Elements

Element tokens emit `XmlWriter` calls in document order, closing each element
after its attributes and children have been written.

### Regular element

A regular element is emitted as a start tag followed by a full end tag.

```pug
div
```

```csharp
xmlWriter.WriteStartElement("div");
// ...attribute declarations (when any)...
xmlWriter.WriteFullEndElement();
```

### Dynamic element

A dynamic element name is evaluated and converted to text when the start tag is
written. Closing the element does not evaluate the name again.

```pug
#{elementName}
```

```csharp
xmlWriter.WriteStartElement((elementName).ToString());
// ...attribute declarations (when any)...
xmlWriter.WriteFullEndElement();
```

### Nested elements

Nested elements are opened from parent to child and closed in reverse order.

```pug
div: span
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteStartElement("span");
// ...child output...
xmlWriter.WriteFullEndElement();
xmlWriter.WriteFullEndElement();
```

### Nested element with a code statement

When an element body declares C# locals, a generated block limits those locals
to that element's child-output scope.

```pug
div
  //- str cannot be accessed outside the div block
  - string str = "PUG"
  span
```

```csharp
xmlWriter.WriteStartElement("div");
{
    string str = "PUG";
    xmlWriter.WriteStartElement("span");
    // ...child output...
    xmlWriter.WriteFullEndElement();
}
xmlWriter.WriteFullEndElement();
```

### Self-closing element

A slash-terminated element uses `WriteEndElement`, allowing `XmlWriter` to emit
the empty-element form.

```pug
br/
```

```csharp
xmlWriter.WriteStartElement("br");
// ...attribute declarations (when any)...
xmlWriter.WriteEndElement();
```

### Static text content

Literal text is passed to `WriteString` so XML-sensitive characters are escaped.

```pug
div Text content
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteString("Text content");
xmlWriter.WriteFullEndElement();
```

### Escaped expression

An escaped rendered expression is converted to text and written through
`WriteString`.

```pug
div= expression
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteString(expression);  // XmlWriterExtensons.WriteString(object)
xmlWriter.WriteFullEndElement();
```

### Unescaped expression

An unescaped rendered expression is converted to text and written through
`WriteRaw`; its value must therefore contain trusted markup.

```pug
div!= expression
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteRawString(expression);  // XmlWriterExtensons.WriteRawString(object)
xmlWriter.WriteFullEndElement();
```

### Text interpolation

Text containing interpolations is emitted as an ordered sequence of literal and
interpolated segments. Escaped interpolations use `WriteString`; unescaped
interpolations use `WriteRaw` and must contain trusted markup.

```pug
div Text #{expression} and !{trustedMarkup}
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteString("Text ");
xmlWriter.WriteString(expression);
xmlWriter.WriteString(" and ");
xmlWriter.WriteRawString(trustedMarkup));
xmlWriter.WriteFullEndElement();
```

### Piped text

Piped text emits its literal, interpolated, and nested element segments in
document order. The space separating `|` from its content is syntax and is not
emitted; whitespace within the content is preserved. Escaped interpolations are
written through `WriteString`.

```pug
div
  | Some text #{expression}
  br/
  | Suffix
```

```csharp
xmlWriter.WriteStartElement("div");
xmlWriter.WriteString("Some text ");
xmlWriter.WriteString(expression);
xmlWriter.WriteStartElement("br");
xmlWriter.WriteEndElement();
xmlWriter.WriteString("Suffix");
xmlWriter.WriteFullEndElement();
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
xmlWriter.WriteStartElement("div");
xmlWriter.WriteString("Some text ");
xmlWriter.WriteString(expression);
xmlWriter.WriteString("\nSuffix");
xmlWriter.WriteFullEndElement();
```

## Attributes

`WriteClass` and `WriteStyle` ignore missing values at runtime. The generated
`null!` expressions bridge those values to the helpers' current non-nullable
`object` parameter type without producing nullable warnings.

### Attribute spread

When an element contains a spread, generated code evaluates its runtime
attribute values and spread expressions once, from left to right, into locals
before writing any attributes. The locals preserve C# side-effect order and let
the same spread supply its `class`, `style`, and ordinary attribute values
without evaluating the spread expression again.

Each spread contributes a separate `class` lookup and a separate `style` lookup
at its position in the source attribute list. A missing key contributes `null`;
it does not stop later spreads from contributing their values. When at least one
spread is present, generated code emits both `WriteClass` and `WriteStyle` even
if there is no explicit attribute with that name, because the keys supplied by
a spread are known only at runtime. An escaped `{...expression}` spread escapes
every value it contributes; an unescaped `{!...expression}` spread marks each
contributed value as raw, including `class` and `style` values.

```pug
div({...attributes})
```

```csharp
IDictionary attributes_0 = attributes;

xmlWriter.WriteStartElement("div");

xmlWriter.WriteClass(
    rawValueIndices: [],
    classes:
    [
        IDictionaryExtensions.TryGetValue(attributes_0, "class", out object? classValue_0)
            ? classValue_0!
            : null!
    ]);

xmlWriter.WriteStyle(
    rawValueIndices: [],
    styles:
    [
        IDictionaryExtensions.TryGetValue(attributes_0, "style", out object? styleValue_0)
            ? styleValue_0!
            : null!
    ]);

xmlWriter.WriteAttributes(
    rawValueIndices: [],
    attributes: [attributes_0]);

// ...child output...
xmlWriter.WriteFullEndElement();
```

For `{!...attributes}`, the generated calls have the same shape but include
index `0` in each `rawValueIndices` collection.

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

The generated writer calls open and close the `{...props}` attribute without
writing a value between them:

```csharp
xmlWriter.WriteStartElement("button");

xmlWriter.WriteStartAttribute("{...props}");
xmlWriter.WriteEndAttribute();

xmlWriter.WriteString("Submit");
xmlWriter.WriteFullEndElement();
```

### Basic attributes

When an element has no spreads or repeated ordinary attribute names, ordinary
attributes are written directly in source order. Class and style values still
use their merge helpers because a single declaration can supply a sequence or
dictionary. Class and ID shorthand values and valueless attributes are static,
unescaped values; the default `=` operator escapes its value. An element may
declare `id` only once, through either shorthand or an ordinary attribute; the
parser rejects a second declaration before lowering.

```pug
-
  string[] classes = ["class-2"];
  Dictionary<string, string> styles = new() { ["width"] = "100%" };
  string attrValue = "xyz";

.class-1#identifier(class=classes style=styles attr-1=attrValue disabled)
```

```csharp
string[] classes = ["class-2"];
Dictionary<string, string> styles = new() { ["width"] = "100%" };
string attrValue = "xyz";

xmlWriter.WriteStartElement("div");

xmlWriter.WriteClass(
    rawValueIndices: [0],
    classes: ["class-1", classes]);

xmlWriter.WriteRawAttribute("id", "identifier");

xmlWriter.WriteStyle(
    rawValueIndices: [],
    styles: [styles]);

xmlWriter.WriteAttributeString("attr-1", attrValue);
xmlWriter.WriteRawAttribute("disabled", "disabled");

// ...child output...
xmlWriter.WriteFullEndElement();
```

### Class

Values supplied through attribute spreads are merged with explicitly declared
classes in source order.

```pug
-
  Dictionary<string, string> defaults = new() { ["class"] = "class-2" };
  string[] arrayClasses = ["class-3"];
  Dictionary<string, string> overrides = new() { ["class"] = "class-4" };

.class-1({...defaults} class=arrayClasses {!...overrides})
```

```csharp
Dictionary<string, string> defaults = new() { ["class"] = "class-2" };
string[] arrayClasses = ["class-3"];
Dictionary<string, string> overrides = new() { ["class"] = "class-4" };

IDictionary defaults_0 = defaults;
object arrayClasses_0 = arrayClasses;
IDictionary overrides_0 = overrides;

xmlWriter.WriteClass(
    rawValueIndices: [0, 3],
    classes:
    [
        "class-1",
        IDictionaryExtensions.TryGetValue(defaults_0, "class", out object? classValue_0)
            ? classValue_0!
            : null!,
        arrayClasses_0,
        IDictionaryExtensions.TryGetValue(overrides_0, "class", out object? classValue_1)
            ? classValue_1!
            : null!
    ]);
```

### Style

Values supplied through attribute spreads are merged with explicitly declared
styles in source order.

```pug
-
  Dictionary<string, string> defaults = new() { ["style"] = "display: block;" };
  Dictionary<string, string> styles = new() { ["width"] = "100%" };
  Dictionary<string, string> overrides = new() { ["style"] = "position: absolute;" };

div({...defaults} style=styles {!...overrides})
```

```csharp
Dictionary<string, string> defaults = new() { ["style"] = "display: block;" };
Dictionary<string, string> styles = new() { ["width"] = "100%" };
Dictionary<string, string> overrides = new() { ["style"] = "position: absolute;" };

IDictionary defaults_0 = defaults;
object styles_0 = styles;
IDictionary overrides_0 = overrides;

xmlWriter.WriteStyle(
    rawValueIndices: [2],
    styles:
    [
        IDictionaryExtensions.TryGetValue(defaults_0, "style", out object? styleValue_0)
            ? styleValue_0!
            : null!,
        styles_0,
        IDictionaryExtensions.TryGetValue(overrides_0, "style", out object? styleValue_1)
            ? styleValue_1!
            : null!
    ]);
```

### Regular attribute resolution

Ordinary attributes and spreads are applied in source order. Whenever an element
contains a spread or repeats a non-`id` ordinary attribute name, generated code
resolves its ordinary attributes as one ordered collection. A later value takes
precedence when a name is repeated; `class` and `style` are exceptions whose
values are merged as shown above. Spread keys are known only at runtime, so an
`id` supplied by a spread participates in this resolution instead of the parser's
single-declaration check.

`XmlWriter` cannot replace an attribute after writing it. Generated code
therefore passes the evaluated attribute items to the ordered `WriteAttributes`
overload in source order. An `IDictionary` item represents a spread; a
`DictionaryEntry` represents an explicit ordinary attribute. The helper
resolves all repeated names before it writes anything, retaining only the last
value and the escaping mode belonging to that winning item. This also prevents
multiple spreads containing the same name from producing duplicate XML
attributes.

```pug
-
  string attrValue = "xyz";
  Dictionary<string, string> defaults = new()
  {
    ["attr-1"] = "default",
    ["attr-2"] = "base"
  };
  Dictionary<string, string> overrides = new()
  {
    ["attr-2"] = "override",
    ["attr-3"] = "added"
  };

div({...defaults} attr-1=attrValue {!...overrides} attr-2!="raw")
```

```csharp
string attrValue = "xyz";
Dictionary<string, string> defaults = new()
{
    ["attr-1"] = "default",
    ["attr-2"] = "base"
};
Dictionary<string, string> overrides = new()
{
    ["attr-2"] = "override",
    ["attr-3"] = "added"
};

// Preserve evaluation order: spread, explicit value, then spread.
IDictionary defaults_0 = defaults;
object attrValue_0 = attrValue;
IDictionary overrides_0 = overrides;

xmlWriter.WriteAttributes(
    rawValueIndices: [2, 3],
    attributes:
    [
        defaults_0,
        new DictionaryEntry("attr-1", attrValue_0),
        overrides_0,
        new DictionaryEntry("attr-2", "raw")
    ]);
```

### Unescaped regular attribute

The `!=` attribute operator writes the value without XML escaping.

```pug
div(attr-1!=attrValue)
```

```csharp
xmlWriter.WriteRawAttribute("attr-1", attrValue);
```

## Filters

A filter is resolved by name from `options.Filters` at render time. Generated
code first builds the complete filter body: literal text is appended unchanged,
and each interpolation is evaluated once in document order and converted to
text. The filter receives that string together with its evaluated named
arguments. Argument expressions are evaluated once in source order; repeated
names retain the last value. Attribute escaping markers do not alter argument
values because filter arguments are data rather than document attributes.

Filters are asynchronous and return trusted markup. Their result is therefore
written with `WriteRaw`. A missing registry entry throws `KeyNotFoundException`
before any filter output is written. Filter names are case-insensitive.

```pug
:markdown(flavor="commonmark" sanitize=true)
  # Welcome #{name}
```

```csharp
System.Text.StringBuilder filterContent_0 = new();
filterContent_0.Append("# Welcome ");
filterContent_0.Append((name).ToString());

System.Collections.Generic.IReadOnlyDictionary<string, object?> filterArguments_0 =
    new System.Collections.Generic.Dictionary<string, object?>
    {
        ["flavor"] = "commonmark",
        ["sanitize"] = true
    };

xmlWriter.WriteRaw
(
    await FilterHelpers.ApplyAsync
    (
        options.Filters,
        "markdown",
        filterContent_0.ToString(),
        filterArguments_0
    )
);
```

Calls without a body or arguments reuse stable empty values and require no
temporary builder or dictionary.

```pug
:plain
```

```csharp
xmlWriter.WriteRaw
(
    await FilterHelpers.ApplyAsync(options.Filters, "plain", string.Empty, FilterHelpers.NoArguments)
);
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
xmlWriter.WriteDocType("html", null, null, null);
```

### Rendered comment

A rendered comment preserves the text following its `//` marker and writes it
to the output document.

```pug
// Rendered comment
```

```csharp
xmlWriter.WriteComment(" Rendered comment");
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
foreach (KeyValuePair<int, string> entry_0 in IEnumerableExtensions.Each<int, string>(expression))
{
    string value = entry_0.Value;
    int key = entry_0.Key;

    xmlWriter.WriteStartElement("div");
    xmlWriter.WriteFullEndElement();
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
foreach (string value in IEnumerableExtensions.Each<string>(expression))
{
    xmlWriter.WriteStartElement("div");
    xmlWriter.WriteString(value);
    xmlWriter.WriteFullEndElement();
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
bool hasValues_0 = false;

foreach (string value in IEnumerableExtensions.Each<string>(expression))
{
    hasValues_0 = true;

    xmlWriter.WriteStartElement("div");
    xmlWriter.WriteString(value);
    xmlWriter.WriteFullEndElement();
}

if (!hasValues_0)
{
    xmlWriter.WriteStartElement("p");
    xmlWriter.WriteString("No values");
    xmlWriter.WriteFullEndElement();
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
    xmlWriter.WriteStartElement("div");
    xmlWriter.WriteFullEndElement();
}
else if (secondCondition)
{
    xmlWriter.WriteStartElement("span");
    xmlWriter.WriteFullEndElement();
}
else
{
    xmlWriter.WriteStartElement("p");
    xmlWriter.WriteFullEndElement();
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
    xmlWriter.WriteStartElement("div");
    xmlWriter.WriteFullEndElement();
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
    xmlWriter.WriteStartElement("div");
    xmlWriter.WriteFullEndElement();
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
        xmlWriter.WriteStartElement("p");
        xmlWriter.WriteString("Administrator");
        xmlWriter.WriteFullEndElement();
        break;
    }

    case Role.User:
    {
        xmlWriter.WriteStartElement("p");
        xmlWriter.WriteString("User");
        xmlWriter.WriteFullEndElement();
        break;
    }

    default:
    {
        xmlWriter.WriteStartElement("p");
        xmlWriter.WriteString("Guest");
        xmlWriter.WriteFullEndElement();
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
capture `xmlWriter` and the surrounding render state. Mixin parameters are
ordinary by-value parameters without attributes or modifiers. When a mixin body
uses the special `block` keyword, the parser appends a caller-block callback to
its generated signature. The runtime exposes one stable
`MixinHelpers.NoContent` callback that completes successfully without producing
output.

### Declaration and call

A mixin declaration produces no output by itself. Invoking the mixin awaits its
local function so asynchronous expressions complete in document order. Because
this declaration does not use `block`, its generated signature and calls contain
only its declared parameters.

```pug
mixin mixinName(string param_1, int param_2)
  div= param_1

+mixinName("value", 42)
```

```csharp
async ValueTask mixinName(string param_1, int param_2)
{
    xmlWriter.WriteStartElement("div");
    xmlWriter.WriteString((param_1).ToString());
    xmlWriter.WriteFullEndElement();
}

await mixinName("value", 42);
```

### Caller block and availability

For a mixin that uses `block`, indented content on its call becomes an async
callback passed as the final argument instead of the missing-content sentinel.
A call without indented content passes `MixinHelpers.NoContent`. When the mixin
evaluates the special `block` identifier, the parser declares a local Boolean
that records whether the callback is not that sentinel. The callback uses a
collision-free generated name because `block` itself remains available to PUG
expressions. Rendering `block` invokes the callback directly. When no caller
content was supplied, the sentinel completes without producing output. Mixins
can test `block` when their output depends on caller-block availability.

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
async ValueTask wrapper(string title, Func<ValueTask> block_1)
{
    bool block = !ReferenceEquals(block_1, MixinHelpers.NoContent);

    xmlWriter.WriteStartElement("article");

    xmlWriter.WriteStartElement("h2");
    xmlWriter.WriteString(title);
    xmlWriter.WriteFullEndElement();

    if (block)
    {
        await block_1();
    }
    else
    {
        xmlWriter.WriteStartElement("p");
        xmlWriter.WriteString("No content");
        xmlWriter.WriteFullEndElement();
    }

    xmlWriter.WriteFullEndElement();
}

await wrapper("Empty", MixinHelpers.NoContent);

await wrapper(
    "Details",
    async () =>
    {
        xmlWriter.WriteStartElement("p");
        xmlWriter.WriteString(await GetBodyAsync());
        xmlWriter.WriteFullEndElement();
    });
```

