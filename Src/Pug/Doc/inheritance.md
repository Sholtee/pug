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
Follow `extends` with top-level block operations and optional mixin declarations:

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

## Declare mixins in a child template

An extending template can declare mixins outside its named blocks:

```pug
extends Layout.pug

mixin greeting(string name)
  p Hello #{name}

block content
  +greeting("World")
```

The layout must define `block content` for this example. Mixins declared at the
top level remain available to the layout and its blocks throughout the inheritance
chain. They may appear before or after the child's block operations, and their
bodies can contain includes or accept [caller blocks](mixins.md#caller-blocks).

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
