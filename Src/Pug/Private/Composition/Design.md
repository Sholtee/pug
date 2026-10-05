# Template Composition Design

Composition resolves PUG includes and inheritance before parsing. It eagerly
produces one complete token stream and a collection of namespace imports, so
the parser and AST lowerer can work independently of source readers and file I/O.
Namespace imports are normalized by tokenization and collected once in
first-discovery order across the entry and its referenced sources.

See [Lexer/Design.md](../Lexer/Design.md) for tokenization,
[Parser/Design.md](../Parser/Design.md) for the downstream AST,
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for lowering, and
[SourceGeneration/Design.md](../SourceGeneration/Design.md) for
compile-time inputs and incremental caching.

## Key classes

| Class | Purpose |
| --- | --- |
| [TemplateComposer](TemplateComposer.cs) | Coordinates source resolution, tokenization, inheritance, and includes; collects imports and reports dependencies and composition errors. |
| [TemplateSource](TemplateSource.cs) | Carries source identity and diagnostic context between composition and caching. |
| [InheritanceComposer](InheritanceComposer.cs) | Combines a root layout with its descendants' named block operations. |
| [ComposedTemplate](ComposedTemplate.cs) | Supplies downstream consumers with complete tokens and distinct namespace imports through read-only collections, independent of open readers. |
| [TemplateTokenizationCache](TemplateTokenizationCache.cs) | Shares tokenization of referenced templates across compositions within a stable source snapshot. |

`TemplateComposer` delegates layout composition to `InheritanceComposer` and uses
`TemplateTokenizationCache` to reuse source tokenization. Each composition has its
own working state and produces a self-contained `ComposedTemplate`.

The caller controls source access through a factory that opens a reader for a
[SourceDocument](../../Public/SourceDocument.cs). This boundary lets runtime
compilers and the source generator use the same composition behavior with
different source providers. The cache has no responsibility for opening sources.

## Workflow

```mermaid
flowchart TD
    entry["Entry path or caller-owned reader"] --> read["Read and tokenize the template"]
    factory["Caller-supplied source factory"] --> read
    read --> inheritance["Resolve inheritance and collect namespace imports"]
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
- **Insertion.** An ordinary include contributes its composed content at the
  indentation of the include directive. A filtered include supplies literal file
  content to the filter without interpreting it as PUG.
- **Lifetime.** Composition finishes reading all required sources before returning.
  It disposes readers opened through the factory, including on failure, and leaves
  a caller-supplied entry reader open. Cancellation propagates through composition.

## Circular dependencies

Includes and inheritance form one dependency relationship for cycle detection.
A source cannot depend on itself through either kind of reference or a mixture
of both. For example, `Page.pug` extending `Layout.pug`, which includes `Page.pug`,
is a cycle. Source identity uses normalized full paths with platform path case rules.

A cycle produces a `SourceException` at the directive that closes the loop,
with a chain such as `Page.pug -> Layout.pug -> Page.pug`. Repeated inclusion in
separate branches is valid; reuse alone does not constitute a cycle.

## Inheritance

The root layout supplies the structure. Descendant templates customize its named
blocks, with ancestors' changes taking effect before their descendants' changes.
Each descendant contributes top-level block operations in source order:

| Operation | Effect |
| --- | --- |
| Replace | Substitute new content for the block's current content. |
| Append | Add content after the block's current content. |
| Prepend | Add content before the block's current content. |

Block names are case-sensitive. Each operation targets a currently active block;
replacing its content can remove nested blocks or introduce new ones for later
operations. The result contains the effective block content at the layout's
indentation, with inheritance directives fully resolved. Ordinary content outside
a descendant's top-level block operations does not contribute to the inherited layout.

## Source locations and diagnostics

Tokens and embedded C# retain their originating document and source spans through
includes, inheritance, and indentation changes. These locations support parser
diagnostics and the lowerer's [source mappings](../ASTLowerer/Design.md#source-mapping).

Resolution failures, cycles, invalid directive placement, unknown blocks, and
duplicate block declarations or operations produce `SourceException` diagnostics
at the relevant source location.
Composition is eager, so source-reading, lexing, and composition failures surface
before a result reaches the parser.

## Tokenization and fragment caching

Caching reduces repeated source reading, tokenization, and composition within
explicit lifetime boundaries:

| Reused result | Scope and responsibility |
| --- | --- |
| Referenced-template tokenization | Shared for a runtime compiler's lifetime or one source-generation iteration. The owner must provide a stable source snapshot. |
| Completed composition fragments | Reused within one entry's composition only. Each entry remains independent for dependency reporting and cycle detection. |

Referenced sources must remain unchanged for the runtime compiler's lifetime;
create a new compiler after changing them. Source generation uses a fresh cache
for each iteration over its `AdditionalFiles` snapshot. There is no automatic
invalidation or source-version lookup within either scope.

Entry templates are always read and composed afresh. Filtered includes are
literal content and do not participate in tokenization caching. Only successful
results are reusable. Independent compositions may share the tokenization cache
concurrently, without a guarantee that simultaneous requests avoid duplicate work.

Reuse must preserve source attribution and cycle detection. Distinct diagnostic
document identities remain separate even when they refer to the same physical
path. Each entry must report its own transitive dependencies, including template
references, filtered literal sources, and failed resolutions. This contract lets
source generation track inputs for
[incremental reuse](../SourceGeneration/Design.md#change-tracking-and-caching).
