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

Block names are case-sensitive. Pug.NET reports errors for unknown block names and
circular template references.

## Repeated block names and operations

A layout may repeat a block name. Each operation updates all current matches:

```pug
//- Layout.pug
header
  block notice
    p Default notice
main
  block notice
    p Default notice
```

```pug
//- Page.pug
extends Layout.pug
block notice
  p Welcome
append notice
  p Enjoy your visit
```

Both locations render “Welcome” followed by “Enjoy your visit.” Parents'
operations run first, then each child's operations run in source order.
A later replacement discards earlier content; successive prepends put the last
addition first.

Only top-level declarations act as operations. Newly introduced nested blocks
become targets for later operations, including those in the same template.
Replacing an outer block removes its previous nested targets.
