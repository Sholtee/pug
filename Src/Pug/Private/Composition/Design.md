# Template Composition Design

Composition resolves PUG includes and inheritance before parsing. It eagerly
produces one complete token stream and a collection of namespace imports, so
the parser and AST lowerer can work independently of source readers and file I/O.

See [Lexer/Design.md](../Lexer/Design.md) for tokenization,
[Parser/Design.md](../Parser/Design.md) for the downstream AST,
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for lowering, and
[SourceGeneration/Design.md](../SourceGeneration/Design.md) for
compile-time inputs and incremental caching.

## Key classes

Each composition call creates fresh mutable working state. The resulting
`ComposedTemplate` exposes tokens and imports through read-only collections and
does not depend on open readers. Inheritance adjusts token indentation by creating
replacement tokens, preserving the original source tokens and their locations.

| Class | Purpose |
| --- | --- |
| [TemplateComposer](TemplateComposer.cs) | Coordinates source resolution, tokenization, namespace collection, inheritance, and recursive includes. |
| [InheritanceComposer](InheritanceComposer.cs) | Applies child block operations to a root layout, then emits tokens with the appropriate indentation. |
| [ComposedTemplate](ComposedTemplate.cs) | Carries the complete token stream and distinct normalized namespace imports into parsing. |

The caller supplies a source factory that opens a `TextReader` for a
[SourceDocument](../../Public/SourceDocument.cs). This keeps the composition
algorithm shared between runtime sources and the source generator's registered
`AdditionalFiles`.

## Workflow

```mermaid
flowchart TD
    entry["Entry path or caller-owned reader"] --> read["Read and tokenize the template"]
    factory["Caller-supplied source factory"] --> read
    read --> headers["Collect namespace imports and read the inheritance header"]
    headers --> inheritance["Resolve parent chain and apply block operations"]
    inheritance --> includes["Expand surviving includes at their insertion points"]
    includes -->|Included PUG template| read
    includes --> result["ComposedTemplate: tokens and imports"]
    result --> parser["Parser: build the Document AST"]
```

Templates without `extends` pass directly to include expansion. Inheritance runs
first, so includes inside replaced block bodies are never opened. Included PUG
templates follow the same workflow and may have their own inheritance chain.

## Includes and source ownership

- **Resolution.** Relative references use the referring document's physical
  directory. The caller controls source access through the source factory; a
  reader-backed template needs a document file path to resolve relative references.
- **Insertion.** Ordinary includes are tokenized at the current indentation.
  Filtered includes supply literal file content to the filter without lexing it
  as PUG. The final stream retains only the entry template's end-of-source token.
- **Lifetime.** Composition finishes reading all required sources before returning.
  It disposes readers opened through the factory, including on failure, and leaves
  a caller-supplied entry reader open. Cancellation propagates through composition.

## Circular dependencies

`TemplateComposer` tracks one active reference chain across includes and
inheritance. Before composing a referenced template, it checks whether that
source is already active, comparing normalized full paths with platform path
case rules. This catches include loops, inheritance loops, and mixed cycles:
for example, `Page.pug` extends `Layout.pug`, which includes `Page.pug`.

A cycle produces a `SourceException` at the directive that closes the loop,
with a chain such as `Page.pug -> Layout.pug -> Page.pug`. References leave the
active chain when their composition branch finishes, so including the same
partial again in a separate branch is allowed.

## Inheritance

The composer reads from the child toward the root, then applies layers from the
root's nearest child toward the requested template. Each layer contributes
top-level named block operations, applied in source order:

| Operation | Effect |
| --- | --- |
| Replace | Discard the block's current bodies and use the new body. |
| Append | Add the new body after the current bodies. |
| Prepend | Add the new body before the current bodies. |

Block names are case-sensitive. Each operation targets a currently active block;
replacing a body can remove nested blocks or introduce new ones for later
operations. Emission removes block declarations and rebases their effective bodies
to the layout's insertion points. Ordinary content outside a child layer's
top-level block operations does not contribute to the inherited layout.

## Source locations and diagnostics

Tokens and embedded C# retain their originating document and source spans through
includes, inheritance, and indentation changes. These locations support parser
diagnostics and the lowerer's [source mappings](../ASTLowerer/Design.md#source-mapping).

Resolution failures, cycles, invalid directive placement, unknown blocks, and
duplicate block declarations or operations produce `SourceException` diagnostics
at the relevant source location.
Composition is eager, so source-reading, lexing, and composition failures surface
before a result reaches the parser.

Composition has no persistent cache. The source generator tracks dependencies
through its source factory and uses the composed result for
[incremental reuse](../SourceGeneration/Design.md#change-tracking-and-caching).
