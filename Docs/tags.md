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

## Static tag names

Write a tag name as `name` or `prefix:name`, as in `h1` or `svg:path`. The local
name and the optional namespace prefix follow the same rules.

- Start with an ASCII letter (`A`–`Z` or `a`–`z`) or an underscore (`_`).
- Continue with any combination of ASCII letters, digits (`0`–`9`), underscores
  (`_`), and hyphens (`-`).

For example, `my-tag_1` and `svg:path1` are valid. In `svg:1path`, the digit
starts the local name, so Pug.NET reports `PUG028`.

A trailing `-` or `:` is separate from the tag name. For example, the `:` in
`li: a` starts [block expansion](#block-expansion).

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

Follow `:` with one or more spaces or tabs to place a child statement on the
same line. When the local name follows the colon directly, as in `else:icon`,
the colon belongs to the tag name.

```pug
ul
  li: a(href="/") Home
```

You can use block expansion with tags, conditionals, loops, case branches,
mixin declarations, and mixin calls. Template directives such as `include`
and `extends` cannot follow `:`.

The child statement can have its own indented body. When you expand a
[conditional](conditionals.md), align `else if` and `else` with the parent tag.

```pug
.class: if ok
  p Yes
else
  p No
```

The selected paragraph stays inside the `div`. When `ok` is `false`, the result
is `<div class="class"><p>No</p></div>`.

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
