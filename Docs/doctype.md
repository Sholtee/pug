# Doctypes

A doctype declaration appears in the template preamble:

```pug
doctype html
```

A bare `doctype` is equivalent to `doctype html`. Pug.NET also recognizes the PugJS
shortcuts `xml`, `transitional`, `strict`, `frameset`, `1.1`, `basic`, `mobile`,
and `plist`. Any other value is emitted verbatim; for example:

```pug
doctype custom stuff
```

```html
<!DOCTYPE custom stuff>
```

Declare the doctype in the entry template or, when using inheritance, in the
root layout. Included Pug templates must omit doctype declarations; an included
template that inherits a layout with a doctype is also rejected.

## Document-sensitive markup

Element closing, Boolean attributes, and [rendered comments](comments.md#comment-text-by-document-mode)
depend on the selected document mode.
`doctype html` selects terse HTML. If you omit the doctype, a static `html` tag
at the start of the template has the same effect, even after leading mixin
declarations. Dynamic tags such as `#{"html"}` do not trigger HTML inference.
Other doctypes use non-terse markup, while `doctype xml` selects XML behavior.

HTML inference applies to the complete composed template and does not insert a
doctype declaration into the output.

| Construct | HTML | Non-terse | XML |
| --- | --- | --- | --- |
| `img` | `<img>` | `<img/>` | `<img></img>` |
| `img/` | `<img/>` | `<img/>` | `<img/>` |
| `input(disabled)` | `<input disabled>` | `<input disabled="disabled"/>` | `<input disabled="disabled"></input>` |
| `// menu -- desktop` | `<!-- menu -- desktop-->` | `PUG025` | `PUG025` |

The void elements `area`, `base`, `br`, `col`, `embed`, `hr`, `img`, `input`,
`link`, `meta`, `param`, `source`, `track`, and `wbr` close automatically in
non-XML modes. Dynamic tag names are never classified as void automatically.

Boolean attribute values supplied explicitly or through a spread follow the
same rules as valueless attributes. `true` emits the attribute, mirrored to
`name="name"` outside terse HTML; `false` and `null` omit it.
