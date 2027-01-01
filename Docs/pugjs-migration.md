# Migrating from PugJS

Pug.NET is inspired by Pug syntax, but it is not a PugJS compatibility layer.
It uses C# expressions and typed .NET models.
Start with one page, then migrate its partials and layouts. Install
[`Pug.NET`](installation.md) in your .NET project first.

## 1. Translate expressions and bindings

A PugJS template using JavaScript locals and [iteration](https://pugjs.org/language/iteration.html):

```pug
h1= title
if items.length
  ul
    each item, index in items
      li(data-index=index)= item
else
  p No items
```

Save the migrated template as `Page.pug`:

```pug
h1= Title
if Items.Length > 0
  ul
    each (string item, int index) in Items
      li(data-index=index)= item
else
  p No items
```

`Title` and `Items` now refer to public readable properties of a .NET model.
Match property names exactly; the PascalCase names here follow C# conventions.
Use Boolean conditions instead of JavaScript truthiness, explicit types for
`each` bindings, and C# APIs in place of JavaScript helpers. C# string literals
use double quotes. See [template data and C#](data-and-csharp.md) for details,
including explicit continuation of multiline expressions.

## 2. Compile and render with a model

Replace the [PugJS compile-and-render call](https://pugjs.org/api/getting-started.html)
with a typed compilation and an asynchronous render:

```csharp
using System;
using Pug;
using Pug.Compilation;

TemplateCompiler compiler = new(CompilationOptions.Default);
CompilationResult<PageData> page = compiler.CompileFile<PageData>("Page.pug");

foreach (Diagnostic diagnostic in page.Diagnostics)
    Console.WriteLine($"{diagnostic.Code}: {diagnostic.Message}");

if (page.IsSuccess)
{
    string html = await page.RenderDelegate.RenderStringAsync
    (
        new PageData("Shopping", new[] { "Bread", "Milk" }),
        RenderOptions.Default
    );
    Console.WriteLine(html);
}

public sealed record PageData(string Title, string[] Items);
```

Run this example with `Page.pug` in the working directory. Keep the successful
render delegate for subsequent renders. Create a new compiler after changing
referenced partials or layouts; see [runtime compilation](compilation.md).
For templates known at build time, [source generation](source-generation.md)
provides an alternative that also supports Native AOT.

## 3. Review compatibility differences

Use this checklist when porting the rest of your templates. The linked
language-reference pages describe each feature in detail.

| Area | Pug.NET behavior |
| --- | --- |
| Expressions | Expressions use C#, and physical line breaks require an explicit continuation marker. See [C# expressions](data-and-csharp.md#c-expressions). |
| Mixin parameters | Nonempty parameter lists require explicitly typed, by-value C# parameters, such as `mixin card(string title)`. See [mixins](mixins.md). |
| Inherited mixins | Extending templates can declare top-level mixins, but declarations in the same scope must have distinct names; a child does not override a parent's mixin. See [inheritance](inheritance.md#declare-mixins-in-a-child-template). |
| Named blocks | Only top-level declarations perform overrides. Nested declarations define targets for later operations, including in the same template; a target must exist when an operation uses it. See [inheritance](inheritance.md#repeated-block-names-and-operations). |
| Standalone layouts | Templates containing named blocks cannot be rendered directly without `extends`; they can still be used as base layouts. See [inheritance](inheritance.md). |
| Blocks in included partials | Included partials with named blocks need their own `extends`; their block names are not available to the including template. See [includes](includes.md). |
| Includes in replaced blocks | Includes inside replaced block bodies are not loaded, so missing files and circular references in that discarded content do not cause errors. See [inheritance](inheritance.md). |
| Content outside child blocks | In extending templates, only top-level block operations and mixin definitions contribute content; other top-level content is silently discarded. See [inheritance](inheritance.md). |
| Include caller bodies | Indented caller bodies on includes and `yield` are not supported. Use [mixin caller blocks](mixins.md#caller-blocks). |
| Each bindings | Bindings are parenthesized, explicitly typed C# declarations; `var` is not accepted. See [iteration](iteration.md). |
| Unbuffered code | Code must contain complete C# statements and cannot own an indented Pug block. See [code](code.md#unbuffered-code). |
| Filters | Register .NET filter delegates through rendering options. Filters run during rendering, evaluate arguments and interpolation, and return trusted markup. Filtered includes remain literal. See [filters](filters.md). |
| Tag interpolation | `#[...]` supports inline tags, but not indentation-based nesting, statements, mixins, or nested tag interpolation. See [tag interpolation](interpolation.md#tag-interpolation). |
| Tag attributes | Keep leading shorthand before the list. Combine later attributes and spreads in one list, in their original order. Convert trailing shorthand to a named attribute at the same position. For example, write `p(class=classes class="tail")` for `p(class=classes).tail`. See [attributes](attributes.md). |
| Attribute spreads | Replace `div&attributes(attrs)` with `div(@attributes=attrs)` for escaped values, or `div(@attributes!=attrs)` only for trusted values that should remain unescaped. See [attribute spreads](attributes.md#attribute-spreads). |
| Inline tag content | Inline content completes the tag body; an indented body cannot follow it. See [tags](tags.md#inline-content-completes-the-body). |
| Piped text | PugJS preserves a tab immediately after the pipe. Pug.NET skips it. To keep the tab, insert a space before it. See [piped text](plain-text.md#piped-text). |
| Raw HTML lines | Unprefixed HTML-looking lines are rejected; use Pug syntax or a trusted unescaped expression. See [raw HTML lines](plain-text.md#raw-html-lines). |
| Mixin call decorations | Mixin calls accept their argument list and an optional caller block, but not tag-style attributes, shorthand, spreads, or inline content. Pass attribute values as regular parameters. See [call syntax](mixins.md#call-syntax). |

## 4. Verify rendered output

Compile each migrated entry template, resolve its [diagnostics](diagnostics.md),
and compare rendered HTML with the PugJS output using representative data,
including empty collections and values containing HTML characters.
Compilation alone does not verify rendering behavior.
