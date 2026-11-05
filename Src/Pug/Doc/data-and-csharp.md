# Template data and C#

PUG binds templates directly to .NET models and evaluates C# in interpolation,
code, attributes, and control flow.

## Data scope

Runtime compilation declares its data contract through
`Compile<TModel>(Stream)`, which returns `CompilationResult<TModel>`. On success,
its `RenderDelegate` is an `AsyncRenderDelegate<TModel>`.
Source-generated templates declare the same contract at assembly scope:

```csharp
[assembly: PugTemplate("Views/Page.pug", typeof(PageData), "Page")]
```

Template expressions can use public readable instance properties of
`RenderingOptions<TModel>.Model` directly by name, with C# type checking. PUG
reads these properties once at the start of each render, so use inexpensive
getters without side effects.

The name `cancellation` provides the current render's cancellation token, also
inside mixins and caller blocks. Avoid shadowing it with your own declarations;
ordinary C# scope rules apply. See [cancellation](rendering.md#cancellation).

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

PUG reserves names beginning with `__pug_` for its own use. Choose a different
prefix if your model properties or template variables already use those names.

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

Set the runtime prefix before constructing `TemplateCompiler`.
Template-authored C# and data properties must not declare names beginning with
the selected prefix. User-defined names are otherwise preserved, so a template
can use ordinary names such as `output`, `options`, and `htmlWriter`:

```pug
- string output = "Hello"
p= output
```

The special mixin name `block` stays the same regardless of the prefix.

For feature-specific C# syntax, see [code](code.md),
[iteration](iteration.md), and [mixins](mixins.md).
