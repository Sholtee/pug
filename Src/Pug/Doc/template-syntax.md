# Template syntax

This page covers PUG syntax whose behavior differs from, or extends, the basic
tag and indentation rules familiar from PugJS.

## Tag interpolation

PUG supports inline tag interpolation with `#[...]`:

```pug
div This is #[span(class=importance): strong important] text
```

Interpolation content must start with a tag. Normal tag-local syntax remains
available, including attributes, class and ID shorthand, dynamic tag names,
attribute spreads, self-closing tags, inline text, and value interpolation.
Colon expansion provides inline tag nesting:

```pug
div #[span(data-kind=kind): strong Hello #{name}]
```

Tag interpolation does not accept layout tokens, so indentation-based nesting
is not available. C# expressions within attributes, dynamic tag names, and
value interpolation may use explicit continuation markers. Rendered
expressions, statement constructs, piped text, mixin calls, pipeless content,
and nested `#[...]` interpolation are not recognized in this mode. A word that
is also a PUG keyword is treated as a tag name here because the interpolation
grammar is tag-only.

## Inline content ends the tag body

PugJS currently accepts inline content followed by an indented body:

```pug
p Hello
  strong world
```

This combination is not described by the official Pug language documentation.
PUG therefore treats the inline content as the complete tag body and rejects
the following indentation. Express both parts through an indented body instead:

```pug
p
  | Hello
  strong world
```

If the combined form becomes part of the official language, PUG may support it
in a future version.

## Raw HTML lines

PugJS accepts unprefixed HTML-looking lines such as:

```pug
<strong>Raw HTML</strong>
```

PUG rejects raw HTML lines. Express the markup with Pug syntax instead:

```pug
strong Raw HTML
```

When an application intentionally supplies an HTML fragment, render it through
an unescaped expression instead:

```pug
!= rawHtml
```

The application is responsible for ensuring that unescaped content is trusted
or sanitized. Rejecting raw HTML keeps templates in one syntax and avoids a
separate parsing path for markup that can already be represented directly.

## Mixin calls

PugJS allows a tag-style attribute list to follow a mixin call:

```pug
+button('Save')(class='primary large' id='save-btn' data-action='save')
```

PUG treats the mixin invocation as complete after its ordinary argument list,
apart from an optional caller block. It does not accept a second parenthesized
attribute list, `.class` or `#id` shorthand, a `{...attributes}` spread, inline
text, rendered expressions, or a dot/pipeless-text continuation. Pass attribute
values as regular parameters instead:

```pug
+button("Save", "primary large", "save-btn", "save")
```

A caller block may use colon expansion for one statement:

```pug
+button("Save", "primary large", "save-btn", "save"): span Additional content
```

An indented caller block remains available for multiple statements:

```pug
+button("Save", "primary large", "save-btn", "save")
  span Additional content
```

A single argument-binding path keeps mixin invocation and parsing simpler. The
mixin decides how parameter values become output attributes.
