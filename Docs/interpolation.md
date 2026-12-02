# Interpolation

Pug.NET evaluates C# expressions and escapes their output by default. Use trusted
output forms only for content that is already safe to render as markup.

## Rendered expressions

Use `=` to render an escaped expression as a complete statement or tag body:

```pug
= Title
h1= Title
```

Use `!=` for trusted, unescaped output:

```pug
article!= TrustedHtml
```

## Text interpolation

Use `#{...}` for an escaped expression inside inline, piped, or pipeless text:

```pug
p Hello #{Name}; status: #{GetStatus()}
```

Use `!{...}` for a trusted expression:

```pug
p Trusted content: !{TrustedHtml}
```

Expressions may use `await`. A multiline C# expression requires the explicit
continuation described in [C# expressions](data-and-csharp.md#c-expressions).

## Tag interpolation

Use `#[...]` to place an inline Pug tag inside text:

```pug
div This is #[span(class=importance): strong important] text
```

Interpolation content must start with a tag. Tag-local syntax remains
available, including attributes, class and ID shorthand, dynamic tag names,
attribute spreads, self-closing tags, inline text, and value interpolation.
Colon expansion provides inline tag nesting:

```pug
div #[span(data-kind=Kind): strong Hello #{Name}]
```

Use `:` for nesting inside tag interpolation; indentation-based nesting is not
supported. C# expressions within attributes, dynamic tag names, and value
interpolation may use explicit continuation markers. Rendered expressions,
statements, piped text, mixin calls, pipeless content,
and nested `#[...]` interpolation are not supported. Pug keywords are treated
as tag names here.

## Escaping model

Template-authored literal text is trusted. Evaluated `=`, `#{...}`, and normal
attribute values are escaped; `!=`, `!{...}`, and `attribute!=value` are not.
Attribute spreads follow the same rule: `{...attributes}` escapes the expanded
values, while `!{...trustedAttributes}` writes them without escaping.
