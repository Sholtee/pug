# Plain text

Pug.NET supports inline text, piped text, and indentation-delimited pipeless text.
Template-authored text is trusted and preserves HTML markup and entities
exactly.

## Inline text

Text following a tag becomes that tag's complete body:

```pug
p This is plain text with a literal <em>element</em>.
```

```html
<p>This is plain text with a literal <em>element</em>.</p>
```

An indented body cannot follow inline text. See
[inline tag content](tags.md#inline-content-completes-the-body).

## Piped text

Prefix a standalone text statement with `|`:

```pug
p
  | Hello #{Name}
  | Welcome back.
```

Piped lines do not add whitespace automatically. Include any required spaces in
the template text.

## Pipeless text

Append `.` to a tag and indent a literal text block below it:

```pug
script.
  if (ready) {
    start();
  }
```

Line breaks and whitespace inside a pipeless block are retained. Text and tag
interpolation remain available inside the block.

## Raw HTML lines

Unlike PugJS, Pug.NET rejects unprefixed HTML-looking lines:

```pug
<strong>Raw HTML</strong>
```

Express the markup with Pug syntax instead:

```pug
strong Raw HTML
```

When an application intentionally supplies an HTML fragment, render it through
an unescaped expression:

```pug
!= rawHtml
```

The application is responsible for ensuring that unescaped content is trusted
or sanitized.
