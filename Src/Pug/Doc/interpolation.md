# Interpolation

PUG evaluates C# expressions and escapes their output by default. Use trusted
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

Use `#[...]` to place an inline PUG tag inside text:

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

Tag interpolation does not accept layout tokens, so indentation-based nesting
is not available. C# expressions within attributes, dynamic tag names, and
value interpolation may use explicit continuation markers. Rendered
expressions, statement constructs, piped text, mixin calls, pipeless content,
and nested `#[...]` interpolation are not recognized in this mode. A word that
is also a PUG keyword is treated as a tag name because this grammar is tag-only.

## Escaping model

Template-authored literal text is trusted. Evaluated `=`, `#{...}`, and normal
attribute values are escaped; `!=`, `!{...}`, and `attribute!=value` are not.
The same choice applies to [attribute spreads](attributes.md#attribute-spreads).
