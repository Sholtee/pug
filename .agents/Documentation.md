# Documentation Conventions

This guide supplements the [repository instructions](Repository.md).

## Agent Instructions

Apply these conventions when writing or extending `AGENTS.md` and `.agents/*.md`:

- Use concise bullets for rules, with one independently actionable rule per bullet.
- Use numbered lists for procedures whose order matters.
- Use short paragraphs to explain behavior, rationale, or tradeoffs when connected prose is clearer.
- Keep conditions, exceptions, and brief clarifications with the rule they qualify.
- Group related rules under descriptive headings. Avoid unnecessary nesting.
- Remove repetition and unnecessary prose while retaining useful explanations.
- Preserve requirement strength, scope, conditions, exceptions, and required ordering when rephrasing.

## Design Documentation

Keep `Design.md` files concise and independent of implementation details. They must accurately describe the existing design and be understandable without reading the source code.

Judge conciseness by relevance and repetition. Remove detail that does not advance understanding; retain enough explanation for a reader to follow how the design works without consulting the implementation.

The core content is:

1. **General module description:** the problem solved, purpose, scope, and place in the system.
2. **Key components table:** component names and concise purposes. Include only components needed to understand the design.
3. **Workflow diagram:** the main data flow, participating components, major stages, and significant branches.
4. **Workflow explanation:** inputs and their meaning, operations performed on the data, outputs and their consumers, important ordering, and responsibility handoffs.

Explain the operating model: how the key abstractions cooperate to perform the module's work. A component inventory and a sequence of stage names are insufficient.

Preserve explanatory detail. Include important state distinctions, interaction contracts, and conceptual transformations when they are necessary to understand the design. Keep their implementation algorithms in source documentation.

Add brief information from these general categories only where it materially explains the design:

- **State, ownership, and lifetime:** per-operation and shared state, mutability, resource ownership, and how long resources and results remain valid.
- **Contracts and constraints:** preconditions, guarantees, responsibility boundaries, and rules collaborators and future changes must preserve, including relevant concurrency, invalidation, failure, and cancellation guarantees.
- **Design decisions and rationale:** known reasons for significant boundaries or approaches, accepted tradeoffs, and resulting limitations. Do not invent rationale from the current implementation.

Use headings suited to the module. The general categories are coverage criteria, not a required section structure. Integrate relevant points into the core content or use module-specific sections to explain the concepts that organize the design. Subjects such as caching or source mapping are not required in every document. Omit empty or repetitive sections.

Include detailed feature semantics only when necessary to explain the architecture. Keep full user-facing behavior and configuration reference in public documentation, and internal behavioral details in source documentation.

Exclude reference catalogues, exhaustive class/member/node/rule inventories, option/default lists, diagnostic ID and exception catalogues, examples, and standalone supporting-reference or further-reading sections. Component names may link directly to their source.

Keep implementation mechanics, internal representations, algorithms, helper-call sequences, optimization details, and generated-code details in source documentation. Describe the architectural guarantee and any known rationale without narrating how method bodies implement it.

Keep each detailed contract with its owning module. Elsewhere, summarize the local responsibility without repeating the full contract. Do not repeat the same explanation in the component overview, workflow, and additional sections.

## Public Documentation

Write public documentation, especially `Src/Pug/Doc/*.md`, from the library user's perspective: what a feature does, when to use it, how to configure it, and which observable behaviors or limitations matter. Prefer practical examples and plain language.

Include technical details only when they help users write templates, integrate the library, make a usage decision, or troubleshoot a problem. Omit internal representations, compiler phases, generated-code structure, and implementation rationale when they do not affect usage. Document relevant architectural responsibilities, relationships, constraints, and design rationale in internal `Design.md` files under the Design Documentation contract above; keep implementation mechanics in source documentation.
