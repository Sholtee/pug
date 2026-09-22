# Template data and C#

PUG binds templates directly to .NET models and evaluates C# in interpolation,
code, attributes, and control flow.

## Data scope

Runtime compilation declares its data contract through
`Compile<TModel>(Stream)`, which returns `RenderDelegate<TModel>`.
Source-generated templates declare the same contract at assembly scope:

```csharp
[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

At render entry, each public readable instance property is copied from
`RenderingOptions<TModel>.Model` into a local variable with the same name. Template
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

For feature-specific C# syntax, see [code](code.md),
[iteration](iteration.md), and [mixins](mixins.md).
