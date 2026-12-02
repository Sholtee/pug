# Pug basics

Pug describes an HTML document through indentation instead of closing tags.
Each indented line belongs to the statement above it:

```pug
doctype html
html
  head
    title= Title
  body
    h1.page-title Hello #{Name}
    ul
      each (string item) in Items
        li= item
```

Use one indentation style consistently throughout a template. Blank lines do
not affect the document tree.

## Tags and attributes

A word at the start of a statement is an HTML tag. Put attributes in
parentheses; commas are optional:

```pug
a.button(href="/docs" data-kind=Kind) Documentation
```

`.button` adds a class and `#content` adds an ID. A statement beginning with a
class or ID shorthand creates a `div`:

```pug
#content.page
  p.lead Welcome
```

Attribute values are C# expressions. See [tags](tags.md) and
[attributes](attributes.md) for dynamic names, Boolean attributes, spreads,
and self-closing elements.

## Text and values

Text after a tag becomes its inline body. Use `|` for a standalone (piped) text
line:

```pug
p Welcome
p
  | Hello #{Name}
```

For multiple lines, append `.` to a tag and indent a pipeless text block:

```pug
p.
  Hello #{Name}
  Welcome back.
```

Pipeless blocks retain line breaks and whitespace, and still support
interpolation.

Template-authored text is trusted. Evaluated values are escaped by default:

```pug
p= Title
p Hello #{Name}
```

Use `!=` or `!{...}` only when a value contains trusted markup. See
[plain text](plain-text.md) and [interpolation](interpolation.md) for the full
output and escaping rules.

## C# expressions and control flow

Pug.NET evaluates C#, not JavaScript. Public readable properties on the template
model are available directly by name:

```pug
if ShowGreeting
  h1= Title
else
  p Nothing to show
```

Collections use explicitly typed bindings:

```pug
each (Product product, int index) in Products
  article(data-index=index)= product.Name
else
  p No products
```

Continue with [template data and C#](data-and-csharp.md), or browse the complete
[language reference](language-reference.md).
