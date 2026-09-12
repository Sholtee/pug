# Code

PUG embeds C# through namespace imports, rendered expressions, and unbuffered
statements.

## Namespace imports

Place `using` directives in the template preamble, before the doctype and
rendered body:

```pug
using System.Linq
using System.Collections.Generic

doctype html
```

Imports are collected across the composed template, including included and
inherited sources. Duplicate normalized imports are emitted once.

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

## Unbuffered code cannot own PUG blocks

PUG does not attach indented template content to an unbuffered C# statement:

```pug
//- Not supported
- for (var x = 0; x < 3; x++)
  li= x
```

Structural control flow over rendered content must use PUG constructs. A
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

Keeping C# statements separate from template-owned blocks avoids special
lowering for arbitrary C# constructs such as `for`, `using`, `lock`, and
`try`/`catch`, including their scoping and clause-association rules.
