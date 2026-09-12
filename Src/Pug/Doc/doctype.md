# Doctypes

A doctype declaration appears in the template preamble:

```pug
doctype html
```

A bare `doctype` is equivalent to `doctype html`. PUG also recognizes the PugJS
shortcuts `xml`, `transitional`, `strict`, `frameset`, `1.1`, `basic`, `mobile`,
and `plist`. Any other value is emitted verbatim; for example:

```pug
doctype custom stuff
```

```html
<!DOCTYPE custom stuff>
```

## Document-sensitive markup

Element closing and Boolean attributes depend on the selected document mode.
`doctype html`, or a static root `html` element when no doctype is declared,
selects terse HTML. Other doctypes use non-terse markup, while `doctype xml`
selects XML behavior.

| Construct | HTML | Non-terse | XML |
| --- | --- | --- | --- |
| `img` | `<img>` | `<img/>` | `<img></img>` |
| `img/` | `<img/>` | `<img/>` | `<img/>` |
| `input(disabled)` | `<input disabled>` | `<input disabled="disabled"/>` | `<input disabled="disabled"></input>` |

Known PugJS void-element names close automatically in non-XML modes. Dynamic
tag names are never classified as void automatically.

Boolean attribute values supplied explicitly or through a spread follow the
same rules as valueless attributes. `true` emits the attribute, mirrored to
`name="name"` outside terse HTML; `false` and `null` omit it.
