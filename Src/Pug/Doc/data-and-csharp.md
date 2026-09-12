# Template data and C#

PUG binds templates directly to .NET models and evaluates C# in interpolation,
code, attributes, and control flow.

## Data scope

Runtime compilation declares its data contract through
`Compile<TData>(Stream)`, which returns `RenderDelegate<TData>`.
Source-generated templates declare the same contract at assembly scope:

```csharp
[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

At render entry, each public readable instance property is copied from
`Options<TData>.Data` into a local variable with the same name. Template
expressions can therefore use those properties directly, similar to
JavaScript's `with` keyword but with C# type checking. Template data should be a
simple POCO with cheap, side-effect-free property getters.

## C# expressions

PugJS evaluates JavaScript expressions. PUG evaluates C# expressions instead,
so JavaScript-specific syntax, truthiness rules, object literals, and runtime
helpers are not expected to work unchanged.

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

## Reserved generated names

Generated renderer parameters and local variables use a configurable reserved
prefix. With the default `__pug_`, these names include `__pug_output`,
`__pug_options`, `__pug_htmlWriter`, and `__pug_entry_0`.

Runtime compilation configures the prefix through
`CompilationOptions.CodeGeneration.InternalVariableNamePrefix`:

```csharp
CompilationOptions options = new()
{
    CodeGeneration = new CodeGenerationOptions
    {
        InternalVariableNamePrefix = "_custom_"
    }
};
```

Source-generated templates read the equivalent
`PugInternalVariableNamePrefix` MSBuild property:

```xml
<PropertyGroup>
  <PugInternalVariableNamePrefix>_custom_</PugInternalVariableNamePrefix>
</PropertyGroup>
```

`TemplateCompiler` snapshots the runtime setting when it is constructed.
Template-authored C# and data properties must not declare names beginning with
the selected prefix. User-defined names are otherwise preserved, so a template
can use ordinary names such as `output`, `options`, and `htmlWriter`:

```pug
- string output = "Hello"
p= output
```

The mixin callback parameter retains its required name, `block`. The prefix is
a naming convention; the generator does not scan user code for collisions with
reserved names.

## Typed mixin parameters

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

## Typed each bindings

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

## Unbuffered code

PUG requires unbuffered code to contain one or more syntactically valid C#
statements, either inline or in a nonempty indented block:

```pug
- var title = "Pug"
-
  var title = "Pug";
  Render(title);
```

Unlike PugJS, an empty bare `-` line is rejected because it adds noise without
changing the template output. Compilation-unit constructs such as namespace
and type declarations are not statements and are also rejected.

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

### Unbuffered code cannot own PUG blocks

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
