# Documentation Conventions

## Agent Instructions

Apply these conventions when writing or editing `AGENTS.md` and `.agents/*.md`.

- Group related rules under descriptive headings. State each rule once and link to it when another section needs it.
- Use concise bullets for independently actionable rules and numbered lists for ordered procedures. Keep conditions and exceptions with their rule.
- Use short paragraphs when behavior, rationale, or tradeoffs need explanation.
- Preserve requirement strength, scope, conditions, exceptions, and required ordering when rephrasing.

## Documentation Updates

- When code or structure changes, update the affected design documents, public documentation, and public API comments.
- Update the directory tree in the root `README.md` for added, removed, renamed, or repurposed directories. List directories only.
- Keep the package history in `HISTORY.md` current when a change affects it.

## Design Documentation

Write each `Design.md` so a reader can understand how the existing module works without reading its source. Keep paragraphs short.

- Describe the problem the module solves, its scope, and its place in the system.
- Give a table of the components needed to understand the design.
- Include a diagram when it clarifies a flow or relationship. Show the participants, major stages, and significant branches, as in the [AST Lowerer workflow](../DotNet/Src/Pug/Private/ASTLowerer/Design.md#workflow). For independent declarations such as those in Polyfills, the component table is sufficient.
- When components cooperate, explain what the inputs mean, how they change, and who consumes the outputs. Call out ordering constraints and handoffs where they matter.
- Keep each detailed contract with its owning module. Elsewhere, describe only the local responsibility. Give each explanation once within a document.
- Include feature semantics only where they explain the architecture. Keep usage and configuration reference in public documentation. Keep internal behavioral details, representations, algorithms, helper sequences, optimizations, and generated-code mechanics in [source documentation](Coding.md#source-comments).
- Omit reference catalogues, exhaustive inventories, option and default lists, diagnostic and exception catalogues, examples, and standalone further-reading sections. Component names may link to their source.

Use headings that fit the module. Answer these questions where they help explain its design.

- What data belongs to one operation, and what do operations share? Who can change that data, who manages resources, and how long are results valid?
- What must the caller provide or check, and what does the module guarantee in return? Mention overlapping calls, failure, or cancellation when they affect those guarantees.
- Why was an important design choice made? Give the known reason and any cost or limitation the choice introduced.

## Public Documentation

- Write public documentation, especially `Docs/*.md`, from the perspective of someone using the library or CLI. Explain what a feature does, when to use it, how to configure it, and its observable behavior and limitations. Prefer practical examples and plain language.
- Include technical details only when they help users write templates, integrate the library, make a usage decision, or troubleshoot a problem.
- For public API additions or behavior changes, write or update XML documentation with useful examples and an `<exception>` entry for every directly thrown exception.
