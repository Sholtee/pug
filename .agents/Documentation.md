# Documentation Conventions

## Agent Instructions

Apply these conventions when writing or editing `AGENTS.md` and `.agents/*.md`.

- Group related rules under descriptive headings. State each rule once and link to it when another section needs it.
- Use concise bullets for independently actionable rules and numbered lists for ordered procedures. Keep conditions and exceptions with their rule.
- Use short paragraphs when behavior, rationale, or tradeoffs need explanation.
- Preserve requirement strength, scope, conditions, exceptions, and required ordering when rephrasing.

## Documentation Updates

- When code or structure changes, update the affected module READMEs, public documentation, and public API comments.
- Update the directory tree in the root `README.md` for added, removed, renamed, or repurposed directories. List directories only.
- Keep the package history in `HISTORY.md` current when a change affects it.

## Public Documentation

- Write public documentation, especially `Docs/*.md`, from the perspective of someone using the library or CLI. Explain what a feature does, when to use it, how to configure it, and its observable behavior and limitations. Prefer practical examples and plain language.
- Include technical details only when they help users write templates, integrate the library, make a usage decision, or troubleshoot a problem.
- For public API additions or behavior changes, write or update XML documentation with useful examples and an `<exception>` entry for every directly thrown exception.
