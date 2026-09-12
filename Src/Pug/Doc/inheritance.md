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

Place `extends` in the template preamble and provide top-level block operations:

```pug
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

Block names use ordinal matching. Duplicate active block names, duplicate
operations within one inheritance layer, unknown target blocks, and circular
source references produce source diagnostics.
