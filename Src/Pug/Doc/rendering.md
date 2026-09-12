# Rendering and HTML

PUG renderers emit UTF-8 markup and leave the supplied output stream open.
Rendering behavior can depend on options and the template's document mode.

## Render formatting

Renderers emit compact markup by default. Set `Options.PrettyPrint` to indent
nested markup:

```csharp
await greeting(output, new Options
{
    PrettyPrint = true
});
```

Pretty printing may introduce significant whitespace between elements. Trusted
markup written by filters or other raw-output constructs is emitted unchanged
rather than reformatted.

## Document-sensitive markup

Element closing and Boolean attributes follow PugJS document modes.
`doctype html`, or a static root `html` element when no doctype is declared,
selects terse HTML. Other doctypes use non-terse markup, while an XML declaration
selects XML behavior.

Custom declarations are emitted verbatim; for example, `doctype custom stuff`
renders `<!DOCTYPE custom stuff>`.

| Construct | HTML | Non-terse | XML |
| --- | --- | --- | --- |
| `img` | `<img>` | `<img/>` | `<img></img>` |
| `img/` | `<img/>` | `<img/>` | `<img/>` |
| `input(disabled)` | `<input disabled>` | `<input disabled="disabled"/>` | `<input disabled="disabled"></input>` |

The PugJS void-element names are recognized exactly in non-XML modes. Dynamic
tag names are never classified as void automatically. An implicit void element
cannot contain meaningful nested content; whitespace-only literal text is
ignored, while other content produces a source diagnostic.

Boolean attribute values supplied explicitly or through a spread use the same
rules as valueless attributes. `true` emits the attribute, mirrored to
`name="name"` outside terse HTML; `false` and `null` omit it.

## Escaping

Template-authored literal text is trusted and preserves HTML markup and
entities exactly. Evaluated `=` and `#{...}` values are HTML-escaped by default;
use `!=` or `!{...}` only for trusted HTML. Evaluated attribute values follow
the same distinction between `=` and `!=`.

This follows the official Pug
[plain-text rules](https://pugjs.org/language/plain-text.html), which explicitly
allow literal HTML in template-authored inline and block text.

## Attribute spreads

PugJS expands an attribute object with a separate `&attributes(...)` tag
modifier whose values are not automatically escaped. PUG instead represents a
spread as an ordered expansion inside the normal parenthesized attribute list.
`{...expression}` escapes every expanded value, while `{!...expression}` writes
every value without escaping:

```pug
//- PugJS
div(attr=value)&attributes(dynamicAttributes)

//- PUG, preserving PugJS escaping behavior
div(attr=value {!...dynamicAttributes})

//- PUG, escaping the expanded values
div(attr=value {...dynamicAttributes})
```

Spreads and ordinary attributes may be interleaved and are applied from left
to right. This makes base values and later overrides explicit in one list:

```pug
div({...base} attr=value {!...trustedOverrides})
```

Here `base` is applied first, the explicit `attr` follows it, and
`trustedOverrides` is applied last. Multiple spreads are allowed, and commas
remain optional separators:

```pug
div(attr=(Type), {...overrides})
```

Only the exact `{...` and `{!...` sequences at an attribute-item boundary
introduce a spread. Wrapping a spread-shaped name in an additional pair of
braces, such as `{{...attributes}}`, emits `{...attributes}` as an ordinary
valueless attribute instead. The final two braces in the first closing run
terminate this raw escape; embedded `}}` is not supported. Framework-style
attribute names remain ordinary attributes:

```pug
template(#default #[dynamicSlot])
button(@click=handler @[dynamicEvent]=handler)
component(:[dynamicAttribute]=value)
```

Valueless attributes are Boolean attributes. Terse HTML uses the name-only
syntax; non-terse and XML output mirror the name as the value.

The PugJS `&attributes(expression)` form produces a targeted migration
diagnostic describing its escaped and unescaped replacements.
