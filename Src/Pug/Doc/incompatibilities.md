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

## No Tag Interpolation

PugJS supports inline tag interpolation with `#[...]`, for example:

```pug
div This is a #[b bold] text
```

PUG does not support this syntax as a structural feature. Inside text content,
`#[...]` is treated as ordinary text. Use regular child nodes and piped text
instead, keeping any required spaces in the surrounding text nodes:

```pug
div
  | This is a
  b
    span bold
  |  text
```

The block form is more regular, supports nested structure naturally, and avoids
extra parser complexity for a feature that is only shorthand for markup that can
already be expressed with existing syntax.
