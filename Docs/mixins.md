# Mixins

Mixins define reusable blocks of Pug. Give each parameter an explicit C# type
and name:

```pug
mixin card(Product product, int index)
  article.card(data-index=index)
    h2= product.Name
```

Call a mixin with `+` and ordinary C# arguments:

```pug
+card(product, index)
```

Templates using `extends` can declare mixins at the top level and call them from
inherited blocks. See [mixins in child templates](inheritance.md#declare-mixins-in-a-child-template).
Declarations in the same scope must have distinct names; inheritance does not
override an existing mixin.

An empty parameter or argument list may omit parentheses. Parameters must be
ordinary, explicitly typed, by-value C# parameters. Attributes and modifiers
such as `params`, `ref`, `out`, `in`, `this`, and `scoped` are rejected. Default
parameter values remain supported.

Mixins and caller blocks can use the surrounding render's `cancellation` token
without adding a parameter or passing a token at each call. Avoid declaring a
parameter with that name: C# can allow it to hide the invocation token used by your
template code. See
[cancellation](rendering.md#cancellation).

Parameter and argument lists can span physical lines when a backtick immediately
precedes each continued LF or CRLF line break:

```pug
+card(product, `
  index)
```

The continuation line's indentation belongs to the C# list. See
[C# expressions](data-and-csharp.md#c-expressions) for continuation rules.

## Caller blocks

A mixin can render the optional body supplied by its caller through the special
`block` statement:

```pug
mixin panel(string title)
  section.panel
    h2= title
    block

+panel("Details")
  p Caller body
```

A caller block may use colon expansion for one statement:

```pug
+panel("Details"): strong Caller body
```

## Call syntax

Unlike PugJS, Pug.NET treats a mixin invocation as complete after its ordinary
argument list, apart from an optional caller block. It does not accept a second
parenthesized attribute list, `.class` or `#id` shorthand, an attribute spread,
inline text, rendered expressions, or a dot/pipeless-text continuation.

Pass attribute values as regular parameters so the mixin decides how they
become output attributes:

```pug
mixin button(string label, string cssClass, string id)
  button(class=cssClass id=id)= label

+button("Save", "primary", "save-btn")
```
