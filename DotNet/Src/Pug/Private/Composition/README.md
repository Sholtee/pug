# Template composition

## Module purpose

[Composition](Walkthrough.md) resolves layouts and includes so the
[parser](../Parser/README.md) can read one token stream. Tokens keep their
original source locations as they move between templates.

## Key types

| Type | Role |
| --- | --- |
| [TemplateCompositionContext](TemplateCompositionContext.cs) | Shares source access, the lexer and cached content across entries while referenced files stay unchanged. |
| [CompositionRequest](CompositionRequest.cs) | Resolves directive paths and shares diagnostics and the active reference chain across requests. |
| [TemplateComposer](TemplateComposer.cs) | Loads each layer with the [lexer](../Lexer/README.md), collects imports and dependencies, resolves the layout and expands surviving includes. |
| [TokenizedTemplate](TokenizedTemplate.cs) | Tracks tokens, named blocks, mixins and include sites while retaining the source's own imports. |
| [IncludeSlot](IncludeSlot.cs) | Replaces an include with a composed body, literal text or an error marker at its original position. |
| [InheritanceComposer](InheritanceComposer.cs) | Applies mixins and block operations to the root layout. Reports unknown blocks and stops before an operation would exceed the chain's token budget. |
| [ComposedTemplate](ComposedTemplate.cs) | Carries available tokens, namespace imports, the declared doctype, diagnostics and dependencies. |