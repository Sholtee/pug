# Comments

Pug.NET supports rendered comments for HTML readers and silent comments for
template authors.

## Rendered comments

Start a comment with `//` to emit an HTML comment:

```pug
// Main navigation
nav
  // Current page
  a(href="/") Home
```

The first comment renders as `<!-- Main navigation-->`. Indented comment text is
captured as part of the same comment rather than parsed as Pug statements.

## Silent comments

Start a comment with `//-` to omit it from rendered output:

```pug
//- The current page is selected by the renderer
nav
```

Silent comments are also allowed in the template preamble before `using`,
`extends`, or the rendered body.
