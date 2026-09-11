# Known Incompatibilities

PUG is inspired by Pug syntax, but it is not a PugJS compatibility layer.
Some differences are intentional because PUG targets .NET and evaluates C#
instead of JavaScript.

## C# Expressions

PugJS evaluates JavaScript expressions in interpolation, code, attributes, and
control flow. PUG evaluates C# expressions in those positions.

This means JavaScript-specific syntax, truthiness rules, object literals, and
runtime helpers are not expected to work unchanged. The reason is deliberate:
templates should bind directly to .NET models and use the same expression
language as the host application.

C# expressions normally end at the next physical line break, even when it
appears inside parentheses, brackets, or braces. Without an explicit
continuation, PUG cannot infer whether an indented line belongs to the C#
condition or describes a nested template node:

```pug
if user
  .IsItAClassOrTheConditionContinuation
  p Welcome
```

Here the condition ends after `user`; PUG interprets the following lines as
template syntax. A backtick immediately followed by an LF or CRLF line break
makes the member-access line part of the condition instead:

```pug
if user `
  .IsItAClassOrTheConditionContinuation
  p Welcome
```

The continuation line's leading whitespace belongs to the C# expression and
does not affect PUG block indentation. The backtick must be the final character
before the line break; intervening spaces disable continuation.

## Runtime Filters

[PugJS filters](https://pugjs.org/language/filters.html) run at compile time and
receive their blocks as literal text, so `#{variable}` is not evaluated and
dynamic content or options are unsupported.

PUG filters run during rendering. Pug interpolations containing C# expressions
and named arguments are evaluated before invocation. Filtered includes remain
literal.

## Typed Mixin Parameters

PugJS mixin declarations use untyped JavaScript parameter names:

```pug
mixin list(items)
```

PUG treats a mixin declaration as a C# method definition, so every nonempty
parameter must include a C# type and name:

```pug
mixin list(string[] items)
```

An empty parameter list remains valid. Parameters must be ordinary, explicitly
typed, by-value C# parameters. Parameter attributes and modifiers such as
`params`, `ref`, `out`, `in`, `this`, and `scoped` are rejected. Default values
remain supported.

## Typed Each Bindings

PugJS each loops use untyped JavaScript bindings:

```pug
each item, index in items
```

PUG requires one or two parenthesized C# variable declarations with explicit
types:

```pug
each (Item item, int index) in items
```

The second key or index declaration remains optional. Untyped bindings and
`var` are rejected because the generated surrounding C# code may require the
declared type outside the immediate iteration statement.

## Nonempty Unbuffered Code

PugJS allows a bare `-` line and treats it as an empty unbuffered code block.
PUG requires unbuffered code to contain one or more syntactically valid C#
statements, either inline or in a nonempty indented block:

```pug
- var title = "Pug"
-
  var title = "Pug";
  Render(title);
```

An empty bare `-` line is rejected because it adds noise without changing the
template output. Compilation-unit constructs such as namespace and type
declarations are not statements and are also rejected.

The end of an inline unbuffered-code line acts as its C# statement terminator,
so its final semicolon is optional:

```pug
- var title = "Pug"
```

```pug
- var title = "Pug";
```

Indented code blocks remain ordinary C# statement lists and therefore require
their normal semicolons:

```pug
-
  var title = "Pug";
  Render(title);
```

## Unbuffered Code Cannot Own PUG Blocks

PugJS allows an unbuffered JavaScript control statement to use an indented Pug
block as its body:

```pug
- for (var x = 0; x < 3; x++)
  li= x
```

PUG does not attach indented template content to an unbuffered C# statement.
Unbuffered code supplies complete C# statements; structural control flow over
rendered content must use PUG constructs. A counting loop can normally be
expressed with `each`:

```pug
each (int x) in Enumerable.Range(0, 3)
  li= x
```

Stateful iteration can instead use `while` with ordinary unbuffered statements:

```pug
- int x = 0
while x < 3
  li= x
  - x++
```

Keeping C# statements separate from template-owned blocks avoids special
lowering for arbitrary C# constructs such as `for`, `using`, `lock`, and
`try`/`catch`, including their scoping and clause-association rules.

## Tag Interpolation

PUG supports inline tag interpolation with `#[...]`, for example:

```pug
div This is #[span(class=importance): strong important] text
```

Interpolation content must start with a tag. Normal tag-local syntax remains
available, including attributes, class and ID shorthand, dynamic tag names,
attribute spreads, self-closing tags, inline text, and value interpolation.
Colon expansion provides inline tag nesting:

```pug
div #[span(data-kind=kind): strong Hello #{name}]
```

Tag interpolation does not accept layout tokens, so indentation-based nesting
is not available. C# expressions within attributes, dynamic tag names, and value
interpolation may use explicit continuation markers. Rendered expressions,
statement constructs, piped text, mixin calls, pipeless content, and nested
`#[...]` interpolation are not recognized in this mode. A word that is also a
PUG keyword is treated as a tag name here because the interpolation grammar is
tag-only.

## Attribute Spreads

PugJS expands an attribute object with a separate `&attributes(...)` tag
modifier whose values are not automatically escaped. PUG instead represents a
spread as an ordered expansion inside the normal parenthesized attribute list.
`{...expression}` escapes every expanded value, while `{!...expression}` writes every value
without escaping:

```pug
//- PugJS
div(attr=value)&attributes(dynamicAttributes)

//- PUG, preserving PugJS escaping behavior
div(attr=value {!...dynamicAttributes})

//- PUG, escaping the expanded values
div(attr=value {...dynamicAttributes})
```

Spreads and ordinary attributes may be interleaved and are applied from left to
right. This makes base values and later overrides explicit in one list:

```pug
div({...base} attr=value {!...trustedOverrides})
```

Here `base` is applied first, the explicit `attr` follows it, and
`trustedOverrides` is applied last. Multiple spreads are allowed, and commas
remain optional separators:

```pug
div(attr=(Type), {...overrides})
```

Only the exact `{...` and `{!...` sequences at an attribute-item boundary introduce
a spread. Wrapping a spread-shaped name in an additional pair of braces, such as
`{{...attributes}}`, emits `{...attributes}` as an ordinary valueless attribute
instead. The final two braces in the first closing run terminate this raw escape;
embedded `}}` is not supported. Framework-style attribute names remain ordinary
attributes:

```pug
template(#default #[dynamicSlot])
button(@click=handler @[dynamicEvent]=handler)
component(:[dynamicAttribute]=value)
```

The PugJS `&attributes(expression)` form produces a targeted migration
diagnostic describing its escaped and unescaped replacements.

## Inline Content Ends the Tag Body

PugJS currently accepts inline content followed by an indented body:

```pug
p Hello
  strong world
```

This combination is not described by the official Pug language documentation.
PUG therefore treats the inline content as the complete tag body and rejects the
following indentation. Express both parts through an indented body instead:

```pug
p
  | Hello
  strong world
```

If the combined form becomes part of the official language, PUG may support it
in a future version.

## No Raw HTML Lines

PugJS accepts unprefixed HTML-looking lines such as:

```pug
<strong>Raw HTML</strong>
```

PUG rejects raw HTML lines. Express the markup with Pug syntax instead:

```pug
strong Raw HTML
```

When an application intentionally supplies an HTML fragment, render it through
an unescaped expression instead:

```pug
!= rawHtml
```

The application is responsible for ensuring that unescaped content is trusted
or sanitized.

This keeps templates in one syntax and avoids a separate parsing path for an
escape hatch whose markup can already be represented directly.

## Mixin Calls Do Not Accept Tag Decorations

PugJS allows a tag-style attribute list to follow a mixin call:

```pug
+button('Save')(class='primary large' id='save-btn' data-action='save')
```

PUG treats the mixin invocation as complete after its ordinary argument list,
apart from an optional caller block. It does not accept a second parenthesized
attribute list, `.class` or `#id` shorthand, a `{...attributes}` spread, inline
text, rendered expressions, or a dot/pipeless-text continuation. Pass
attribute values as regular parameters instead:

```pug
+button("Save", "primary large", "save-btn", "save")
```

A caller block may use colon expansion for one statement:

```pug
+button("Save", "primary large", "save-btn", "save"): span Additional content
```

An indented caller block remains available for multiple statements:

```pug
+button("Save", "primary large", "save-btn", "save")
  span Additional content
```

A single argument-binding path keeps mixin invocation and parsing simpler. The
mixin decides how parameter values become output attributes.
