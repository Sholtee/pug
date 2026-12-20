# Comments

Pug.NET supports rendered comments for HTML readers and silent comments for
template authors.

## Rendered comments

Start a comment with `//` to emit an HTML comment.

```pug
// Main navigation
nav
  // Current page
  a(href="/") Home
```

The first comment renders as `<!-- Main navigation-->`. Indented lines become
part of the same comment, so the rules below apply to the entire block.

### Comment text by document mode

In HTML mode, a comment can contain double hyphens (`--`) or end with a
hyphen (`-`).

```pug
doctype html
// menu -- desktop
nav Links
```

With the default rendering options, this produces the following HTML.

```html
<!DOCTYPE html><!-- menu -- desktop--><nav>Links</nav>
```

Without `doctype html`, this example uses non-terse mode, where `--` is invalid.
See [how Pug.NET selects the document mode](doctype.md#document-sensitive-markup).

## Silent comments

Start a comment with `//-` to omit it from rendered output. The restrictions
above do not apply to silent comments.

```pug
//- The current page is selected by the renderer
nav
```

Silent comments are also allowed in the template preamble before `using`,
`extends`, or the rendered body.
