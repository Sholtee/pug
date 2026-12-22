# Code

Pug.NET embeds C# through namespace imports, rendered expressions, and unbuffered
statements.

## Namespace imports

Place `using` directives in the template preamble, before the doctype and
rendered body:

```pug
using System.Linq
using System.Collections.Generic

doctype html
```

Imports from included templates and inherited layouts are available throughout
the template. Repeated imports are allowed.

## Rendered code

Use `=` and `#{...}` for escaped expression output or `!=` and `!{...}` for
trusted output. See [interpolation](interpolation.md).

## Unbuffered code

Prefix an inline C# statement with `-`, or indent a statement list below a bare
`-`:

```pug
- var title = "Pug"
-
  title = title.ToUpperInvariant();
  Track(title);
```

The end of an inline unbuffered-code line acts as its C# statement terminator,
so its final semicolon is optional. Indented code blocks are ordinary C#
statement lists and require their normal semicolons.

Unbuffered code must contain one or more syntactically valid C# statements. An
empty bare `-` is rejected. Compilation-unit constructs such as namespace and
type declarations are not statements and are also rejected.

### Control flow in unbuffered code

You can use `break` and `continue` in a C# loop, `break` in a C# `switch`, and
`return` in a local function or lambda.

If you use `- break` or `- continue` to control a Pug loop, or `- return` to exit
a mixin or stop rendering the template, compilation fails with
[PUG024](diagnostics.md).

Pug.NET also reports `PUG024` for `goto`, `goto case`, and `goto default` in
unbuffered code, even when the target is in the same snippet. Local functions
and lambdas follow C# control flow rules within their own bodies.

Use the `while` condition to decide when to stop a loop. To skip items, use
`if`. This example skips zero and renders `<p>1</p><p>2</p>`.

```pug
each (int value) in new[] { 1, 0, 2 }
  if value != 0
    p= value
```

## Unbuffered code cannot own Pug blocks

Pug.NET does not attach indented template content to an unbuffered C# statement:

```pug
//- Not supported
- for (var x = 0; x < 3; x++)
  li= x
```

Structural control flow over rendered content must use Pug constructs. A
counting loop can normally use `each`:

```pug
each (int x) in Enumerable.Range(0, 3)
  li= x
```

Stateful iteration can use `while` with ordinary unbuffered statements:

```pug
- int x = 0
while x < 3
  li= x
  - x++
```
