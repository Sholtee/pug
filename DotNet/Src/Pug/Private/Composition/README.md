# Template composition

## Module purpose

[Composition](Walkthrough.md) resolves layouts and includes so the
[parser](../Parser/README.md) can read one token stream. Tokens keep their
original source locations as they move between templates.

## Key types

| Type | Role |
| --- | --- |
| [TemplateCompositionContext](TemplateCompositionContext.cs) | Shares source access, the lexer and cached content across entries while referenced files stay unchanged. |
| [CompositionRequest](CompositionRequest.cs) | Identifies the source to read and tracks the chain of references leading to it. |
| [TemplateComposer](TemplateComposer.cs) | Uses the [lexer](../Lexer/README.md) to read sources, collects namespace imports, resolves relative paths and expands includes. |
| [TokenizedTemplate](TokenizedTemplate.cs) | Tracks tokens, named blocks, mixins and include sites while retaining the source's own imports. |
| [InheritanceComposer](InheritanceComposer.cs) | Applies child templates' block changes and mixins to the root layout. |
| [ComposedTemplate](ComposedTemplate.cs) | Carries available tokens, namespace imports, the declared doctype, diagnostics and dependencies. |