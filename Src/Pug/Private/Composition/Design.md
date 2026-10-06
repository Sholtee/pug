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

## Key components

| Component | Purpose |
| --- | --- |
| [TemplateComposer](TemplateComposer.cs) | Coordinates source resolution, tokenization, inheritance, and includes; collects imports and reports dependencies and composition errors. |
| [TemplateReference](TemplateReference.cs) | Identifies a source, its diagnostic context, and whether it is used as PUG or literal content. |
| [TokenizedTemplate](TokenizedTemplate.cs) | Retains the source body and extracted headers for composition and reuse. |
| [InheritanceComposer](InheritanceComposer.cs) | Combines a root layout with its descendants' named block operations. |
| [ComposedTemplate](ComposedTemplate.cs) | Supplies downstream consumers with complete tokens and distinct namespace imports through read-only collections, independent of open readers. |
| [CompositionResult](CompositionResult.cs) | Reports a composed template or source error together with the dependencies encountered, including on failure. |
| [TemplateCompositionCache](TemplateCompositionCache.cs) | Shares tokenization and completed fragments across compositions within a stable source snapshot. |

`TemplateComposer` delegates layout composition to `InheritanceComposer` and uses
`TemplateCompositionCache` to reuse source tokenization and completed fragments.
Each composition owns its active reference chain and dependency reporting.
Published source and fragment results must remain unchanged so independent
compositions can safely share them.

The caller controls source access through a factory that opens a reader for a
[SourceDocument](../../Public/SourceDocument.cs). This boundary lets runtime
compilers and the source generator use the same composition behavior with
different source providers. The cache has no responsibility for opening sources.

## Workflow

```mermaid
flowchart TD
    entry["Entry path or caller-owned reader"] --> read["Read and tokenize the template"]
    factory["Caller-supplied source factory"] --> read
    cache["TemplateCompositionCache: stable source snapshot"] -.->|Tokenized referenced sources| read
    read --> inheritance["Resolve inheritance and collect namespace imports"]
    inheritance --> includes["Expand surviving includes at their insertion points"]
    includes -->|Included PUG template| read
    cache -.->|Completed include fragments| includes
    includes --> result["CompositionResult: template and dependencies"]
    result -->|Tokens and imports| parser["Parser: build the Document AST"]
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

`TemplateCompositionCache` reduces repeated source reading, tokenization, and
composition. A fragment is a completed included template with its inheritance and
nested includes resolved, together with its namespace imports and transitive
dependencies. It is independent of the include location and model type.

Tokenized layouts remain reusable inputs to inheritance; each template's block
overrides are composed independently. Reusing a fragment must preserve the
indentation of each insertion without changing the cached content.

| Reused result | Scope and responsibility |
| --- | --- |
| Referenced-template tokenization, including layouts | Shared for a runtime compiler's lifetime or one source-generation iteration. The owner must provide a stable source snapshot. |
| Completed include fragments, including direct or transitive literal dependencies | Shared across entries within the same source snapshot. |

All referenced sources, including filtered literal includes, must remain unchanged
for the runtime compiler's lifetime; create a new compiler after changing them.
Source generation uses a fresh cache for each iteration over its `AdditionalFiles`
snapshot. There is no automatic invalidation or source-version lookup within either
scope.

Entry templates are always read and composed afresh, even when their path was
previously included. Filtered includes supply literal content without PUG
tokenization, and completed fragments retain that content for reuse. Literal
sources follow the same stability contract as referenced PUG sources.

The reuse contract applies to both cache lifetimes:

- **Publication and concurrency.** Only successful tokenization and completed
  fragments are reusable. Failure or cancellation must not publish an incomplete
  fragment; already completed children remain reusable. Independent compositions
  may share the cache concurrently, but simultaneous misses can duplicate work.
  Cache hits must still honor cancellation.
- **Cycle detection.** A fragment's template dependencies must not intersect the
  active reference chain. A conflict requires composition in the current context
  so the diagnostic identifies the directive that closes the loop. Literal
  dependencies cannot introduce a template cycle.
- **Source attribution.** Cache identity distinguishes diagnostic document names
  even for the same normalized physical path. Tokens and embedded C# retain their
  original locations at every insertion.
- **Imports and dependencies.** Reuse preserves namespace imports in
  first-discovery order and reports the fragment's transitive dependencies for
  every entry. Dependency tracking distinguishes PUG and literal uses of the same
  file and retains encountered dependencies, including missing sources, on failure.

These guarantees let source generation track inputs for
[incremental reuse](../SourceGeneration/Design.md#change-tracking-and-caching).
