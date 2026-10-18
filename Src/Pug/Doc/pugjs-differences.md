# PugJS differences

PUG is inspired by Pug syntax, but it is not a PugJS compatibility layer. Some
differences are intentional because PUG targets .NET and evaluates C# instead
of JavaScript.

Use this page as a migration checklist. The linked language-reference pages are
the canonical descriptions of PUG behavior.

| Area | PUG behavior |
| --- | --- |
| Expressions | Expressions use C#, and physical line breaks require an explicit continuation marker. See [C# expressions](data-and-csharp.md#c-expressions). |
| Mixin parameters | Nonempty parameter lists require explicitly typed, by-value C# parameters. See [mixins](mixins.md). |
| Inherited mixins | Extending templates can declare top-level mixins, but declarations in the same scope must have distinct names; a child does not override a parent's mixin. See [inheritance](inheritance.md#declare-mixins-in-a-child-template). |
| Named blocks | Only top-level declarations perform overrides. Nested declarations define targets for later operations, unlike PugJS's nested overrides. See [inheritance](inheritance.md#repeated-block-names-and-operations). |
| Each bindings | Bindings are parenthesized, explicitly typed C# declarations; `var` is not accepted. See [iteration](iteration.md). |
| Unbuffered code | Code must contain complete C# statements and cannot own an indented PUG block. See [code](code.md#unbuffered-code). |
| Filters | Filters run during rendering, evaluate arguments and interpolation, and return trusted markup. Filtered includes remain literal. See [filters](filters.md). |
| Tag interpolation | `#[...]` supports inline tags, but not indentation-based nesting, statements, mixins, or nested tag interpolation. See [tag interpolation](interpolation.md#tag-interpolation). |
| Attribute spreads | Spreads appear inside the normal attribute list and distinguish escaped `{...value}` from trusted `{!...value}` expansion. See [attribute spreads](attributes.md#attribute-spreads). |
| Inline tag content | Inline content completes the tag body; an indented body cannot follow it. See [tags](tags.md#inline-content-completes-the-body). |
| Raw HTML lines | Unprefixed HTML-looking lines are rejected; use PUG syntax or a trusted unescaped expression. See [raw HTML lines](plain-text.md#raw-html-lines). |
| Mixin call decorations | Mixin calls accept their argument list and an optional caller block, but not tag-style attributes, shorthand, spreads, or inline content. See [call syntax](mixins.md#call-syntax). |
