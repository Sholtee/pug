# Attributes

Place any `.class` and `#id` shorthand before the tag's optional attribute
list. Use one pair of parentheses for all named attributes and spreads.
Separate unambiguous attributes with whitespace, or use commas to terminate
their expressions explicitly. The list can span multiple lines.

```pug
a.button(href="/docs") Documentation
input(
  type="checkbox"
  name="agreement"
  checked=Accepted
)
```

Attribute values are C# expressions. Literal and evaluated values are escaped
by default; use `!=` only for trusted content:

```pug
p(title=UnsafeText data-template!=TrustedAttribute) Attributes
```

## Commas

Commas separate attribute values. They are optional when the end of each
expression is unambiguous, so these simple forms are equivalent:

```pug
a(href="/docs" title=Title) Documentation
a(href="/docs", title=Title) Documentation
```

Use a comma when the following attribute could be consumed as part of the C#
expression. Without the comma below, `Value is string hidden` is a valid C#
declaration pattern, so `hidden` would belong to `data-kind` instead of becoming
a Boolean attribute:

```pug
div(data-kind=Value is string, hidden)
```

A comma follows the item it terminates. A trailing comma before `)` is allowed,
which can make multiline lists easier to edit:

```pug
input(
  type="checkbox",
  name="agreement",
  checked=Accepted,
)
```

A comma cannot begin an attribute item, and repeated commas are invalid.

## Multiline expressions

An attribute expression normally ends at the next physical line break, even
when the C# syntax contains parentheses, brackets, or braces. Put a backtick as
the final character before an LF or CRLF line break to continue the expression:

```pug
a(
  href=Routes `
    .Documentation,
  title=Title
) Documentation
```

The continuation line's leading whitespace belongs to the C# expression and
does not affect Pug block indentation. The backtick must immediately precede
the line break; trailing spaces after it disable continuation. See
[C# expressions](data-and-csharp.md#c-expressions) for the general rule.

## Classes and styles

Class shorthand and explicit class values are merged in source order. A class
value can be a string or an enumerable of values:

```pug
div.card.featured(class=AdditionalClasses)
```

Repeated style values are also merged. A style value can be a string or an
`IDictionary`, including a JSON model object. Dictionary entries render as
`name:value;` declarations.

## Boolean attributes

An attribute without a value is Boolean. An evaluated `true` value emits the
attribute, while `false` and `null` omit it:

```pug
input(disabled checked=IsChecked hidden=IsHidden)
```

Terse HTML writes a name-only attribute. Non-terse and XML output mirror the
name as its value. See [doctypes](doctype.md).

## Framework-style names

Quote an attribute name when it contains punctuation that would otherwise end
the name, such as the parentheses in an event binding. Single and double quotes
are accepted and are not part of the rendered name:

```pug
button("(click)"="play()") Play
```

Framework-style names remain ordinary attributes, including dynamic segments:

```pug
template(#default #[dynamicSlot])
button(@click=handler @[dynamicEvent]=handler)
component(:[dynamicAttribute]=value)
```

## Attribute spreads

Use `{...expression}` inside an attribute list to expand an `IDictionary`, a
Pug.NET JSON model object, or a C# object. Dictionaries contribute their entries,
JSON objects contribute their normalized member names, and C# objects contribute
the public, readable, non-indexed instance properties of the expression's
declared type. For example, `button({...JsonData.attrs})` spreads the members of
the `attrs` object in a `JsonModel`. Each value is escaped by default.

Use `!{...expression}` for trusted values that should be written without escaping.
After a C# attribute value, use a comma before a raw spread. Without the comma,
C# can read the bang as its postfix null-forgiving operator.

```pug
- var attrs = new { @class = "action", title = "Save & close" }
- var trusted = new System.Collections.Hashtable { ["data-label"] = "A &amp; B" }
button({...attrs} type="button", !{...trusted}) Save
```

```html
<button class="action" title="Save &amp; close" type="button" data-label="A &amp; B">Save</button>
```

Spreads and ordinary attributes are applied from left to right. Classes and
styles are merged; later ordinary values replace earlier values with the same
name. Multiple spreads can appear in the same list.

```pug
div(attr=(Type), {...overrides})
```

PugJS uses a separate, unescaped `&attributes(...)` modifier. The Pug.NET
equivalents are:

```pug
//- PugJS
div(attr=value)&attributes(dynamicAttributes)

//- Pug.NET, preserving PugJS escaping behavior
div(attr=value, !{...dynamicAttributes})

//- Pug.NET, escaping the expanded values
div(attr=value {...dynamicAttributes})
```

To write a literal attribute name that looks like a spread, quote the name:

```pug
button("{...attributes}") Play
button('!{...attributes}') Play
```

These are ordinary valueless attributes. The quotes are removed from the name,
and `attributes` is not evaluated. Doubled braces have no special meaning.

If you use the PugJS `&attributes(expression)` syntax, the error message shows
the escaped and unescaped Pug.NET alternatives.
