# PugJS differences

PUG is inspired by Pug syntax, but it is not a PugJS compatibility layer. Some
differences are intentional because PUG targets .NET and evaluates C# instead
of JavaScript.

Use this page as a migration checklist. The linked feature pages are the
canonical descriptions of PUG behavior.

| Area | PUG behavior |
| --- | --- |
| Expressions | Expressions use C#, and physical line breaks require an explicit continuation marker. See [C# expressions](data-and-csharp.md#c-expressions). |
| Mixin parameters | Nonempty parameter lists require explicitly typed, by-value C# parameters. See [typed mixin parameters](data-and-csharp.md#typed-mixin-parameters). |
| Each bindings | Bindings are parenthesized, explicitly typed C# declarations; `var` is not accepted. See [typed each bindings](data-and-csharp.md#typed-each-bindings). |
| Unbuffered code | Code must contain complete C# statements and cannot own an indented PUG block. See [unbuffered code](data-and-csharp.md#unbuffered-code). |
| Filters | Filters run during rendering, evaluate arguments and interpolation, and return trusted markup. Filtered includes remain literal. See [filters](filters.md). |
| Tag interpolation | `#[...]` supports tag-local syntax but not layout tokens, statements, mixins, or nested tag interpolation. See [tag interpolation](template-syntax.md#tag-interpolation). |
| Attribute spreads | Spreads appear inside the normal attribute list and distinguish escaped `{...value}` from trusted `{!...value}` expansion. See [attribute spreads](rendering.md#attribute-spreads). |
| Inline tag content | Inline content completes the tag body; an indented body cannot follow it. See [inline content](template-syntax.md#inline-content-ends-the-tag-body). |
| Raw HTML lines | Unprefixed HTML-looking lines are rejected; use Pug syntax or a trusted unescaped expression. See [raw HTML lines](template-syntax.md#raw-html-lines). |
| Mixin call decorations | Mixin calls accept their argument list and an optional caller block, but not tag-style attributes, shorthand, spreads, or inline content. See [mixin calls](template-syntax.md#mixin-calls). |
