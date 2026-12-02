# Tags

A tag name at the start of a statement creates an element. Indentation defines
its children:

```pug
ul
  li Item A
  li Item B
```

```html
<ul><li>Item A</li><li>Item B</li></ul>
```

## Class and ID shorthand

Append `.class-name` and `#id` to a tag. Multiple classes are allowed, while an
element can have only one ID:

```pug
section.card.featured#summary
```

A statement beginning with a class or ID shorthand uses `div` as its implicit
tag:

```pug
#content.page
  .notice Ready
```

## Block expansion

Use `:` to place one child statement on the same line:

```pug
ul
  li: a(href="/") Home
```

Block expansion is available to tags, conditionals, loops, case branches, and
mixin calls. The expanded statement cannot use template directives such as
`include` and `extends`, or have an indented body.

## Dynamic tag names

Use a C# expression inside `#{...}` where a tag name would normally appear:

```pug
#{componentTag}(data-id=Item.Id) Content
```

The evaluated value becomes the element name and must be a valid qualified XML
name.

## Self-closing tags

Append `/` to close any element explicitly:

```pug
component(data-id=Item.Id)/
```

Known HTML void elements such as `img`, `input`, and `meta` close automatically
outside XML mode. Dynamic tag names are never classified as void automatically.
See [doctypes](doctype.md) for the exact closing forms used by each document
mode.

An implicit void element cannot contain meaningful nested content.
Whitespace-only literal text is ignored, while other content produces a source
diagnostic.

## Inline content completes the body

PugJS currently accepts inline content followed by an indented body:

```pug
p Hello
  strong world
```

Pug.NET treats inline content as the complete tag body and rejects the following
indentation. Keep both parts inline with [tag interpolation](interpolation.md#tag-interpolation):

```pug
p Hello #[strong world]
```

Or put both parts in an indented body:

```pug
p
  | Hello
  strong world
```
