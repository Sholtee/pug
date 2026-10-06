# Template inheritance

Template inheritance lets an entry template extend a layout and replace or
augment named blocks.

## Define a layout

Declare named extension points with `block`:

```pug
doctype html
html
  head
    title Site
    block head
  body
    main
      block content
        p Default content
```

A block may be empty or provide default content.

## Extend the layout

Place any `using` directives at the top of the template, before `extends`.
Follow `extends` with top-level block operations:

```pug
using System.Linq

extends Layout.pug

block head
  meta(name="description" content="Page")

block content
  h1 Page
```

An `extends` path follows the same resolution rules as an
[include](includes.md). Inheritance may span multiple layout levels.

## Replace, prepend, and append

`block name` replaces inherited content. Use `prepend` or `append` to retain the
existing content and add to it:

```pug
prepend content
  p Before

append content
  p After
```

The longer `block prepend content` and `block append content` forms are also
accepted.

Block names are case-sensitive. PUG reports errors for duplicate active blocks,
repeated changes to a block at the same inheritance level, unknown block names,
and circular template references.
