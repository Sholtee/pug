# Attributes

Put attributes in parentheses after a tag. Separate unambiguous attributes with
whitespace, or use commas to terminate their expressions explicitly. An
attribute list may span multiple lines:

```pug
a(href="/docs" class="button") Documentation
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

Commas terminate attribute expressions explicitly. They are optional when the
C# parser can determine where one value ends and the next attribute begins, so
these simple forms are equivalent:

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
does not affect PUG block indentation. The backtick must immediately precede
the line break; trailing spaces after it disable continuation. See
[C# expressions](data-and-csharp.md#c-expressions) for the general rule.

## Classes and styles

Class shorthand and explicit class values are merged in source order. A class
value can be a string or an enumerable of values:

```pug
div.card.featured(class=AdditionalClasses)
```

Repeated style values are also merged. A style value can be a string or an
`IDictionary`; dictionary entries are rendered as `name:value;` declarations.

## Boolean attributes

An attribute without a value is Boolean. An evaluated `true` value emits the
attribute, while `false` and `null` omit it:

```pug
input(disabled checked=IsChecked hidden=IsHidden)
```

Terse HTML writes a name-only attribute. Non-terse and XML output mirror the
name as its value. See [doctypes](doctype.md).

## Framework-style names

Framework-style names remain ordinary attributes, including dynamic segments:

```pug
template(#default #[dynamicSlot])
button(@click=handler @[dynamicEvent]=handler)
component(:[dynamicAttribute]=value)
```

## Attribute spreads

Use `{...expression}` inside an attribute list to expand an `IDictionary` and
escape its values. Use `{!...expression}` only when every expanded value is
trusted and should be written without escaping:

```pug
div({...defaults} class="selected" {!...trustedOverrides})
```

Spreads and ordinary attributes are applied from left to right. Classes and
styles are merged; later ordinary values replace earlier values with the same
name. Multiple spreads are allowed, and commas remain optional:

```pug
div(attr=(Type), {...overrides})
```

PugJS uses a separate, unescaped `&attributes(...)` modifier. The PUG
equivalents are:

```pug
//- PugJS
div(attr=value)&attributes(dynamicAttributes)

//- PUG, preserving PugJS escaping behavior
div(attr=value {!...dynamicAttributes})

//- PUG, escaping the expanded values
div(attr=value {...dynamicAttributes})
```

Only the exact `{...` and `{!...` sequences at an attribute-item boundary
introduce a spread. Wrapping a spread-shaped name in another pair of braces,
such as `{{...attributes}}`, emits `{...attributes}` as an ordinary valueless
attribute. The final two braces in the first closing run terminate this raw
escape; embedded `}}` is not supported.

The PugJS `&attributes(expression)` form produces a targeted migration
diagnostic describing its escaped and unescaped replacements.
