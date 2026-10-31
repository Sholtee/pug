# Template Composition Design

Composition resolves PUG includes and inheritance before parsing. A successful
composition supplies a complete token stream together with namespace imports,
the explicit document declaration, diagnostics, and dependencies. Eager composition
lets the parser and AST lowerer work independently of source readers and file I/O.
Runtime compilation and source generation share this behavior through caller-supplied
source access.

## Key components

| Component | Purpose |
| --- | --- |
| [TemplateComposer](TemplateComposer.cs) | Coordinates source access, tokenization, inheritance, include expansion, and result reporting. |
| [TokenizedTemplate](TokenizedTemplate.cs) | Holds an immutable template snapshot with its composition structure and namespace imports. |
| [IncludeSlot](Slots/IncludeSlot.cs), [BlockSlot](Slots/BlockSlot.cs), [MixinSlot](Slots/MixinSlot.cs) | Connect template content to include, block, and mixin composition operations. |
| [InheritanceComposer](InheritanceComposer.cs) | Combines a root layout with descendant block operations and retained mixins. |
| [ReferenceValidator](ReferenceValidator.cs) | Owns the active reference chain and validates references and fragment reuse against it. |
| [ComposedTemplate](ComposedTemplate.cs) | Carries available content, diagnostics, imports, and dependencies to downstream consumers. |
| [TemplateCompositionCache](TemplateCompositionCache.cs) | Reuses tokenized sources and completed include fragments within a stable source snapshot. |

## Workflow

```mermaid
flowchart TD
    entry["Entry document: path or reader"] --> read["TemplateComposer: load and tokenize entry and parents"]
    factory["Caller-supplied source factory"] --> read
    cache["TemplateCompositionCache"] -.->|Tokenized referenced sources| read
    read -->|TokenizedTemplate snapshots| inheritance["InheritanceComposer: combine layout and descendant contributions"]
    inheritance --> includes["TemplateComposer: expand surviving includes"]
    includes -->|Included PUG template| read
    cache -.->|Completed fragments| includes
    validator["ReferenceValidator: active dependency chain"] -.-> read
    validator -.-> includes
    includes --> body["Produce the effective template body"]
    body --> result["ComposedTemplate: tokens, imports, diagnostics, dependencies"]
    result --> consumers["Parser or source generator"]
```

The input identifies the entry document and supplies source access. The composer
resolves relative references against the referring document and determines whether
referenced content is PUG or literal text. The source factory supplies readers;
composition owns the interpretation and relationships of those sources.

The workflow transforms source snapshots into an effective layout, expands its
remaining includes, and produces content ready for parsing. Namespace imports
travel with contributing content. Diagnostics and encountered dependencies
accompany the result for reporting and source-generation change tracking.

## Snapshots and composition operations

A `TokenizedTemplate` represents a source or an intermediate composition. It retains
the includes, named blocks, and top-level mixins that composition can act on.
Keeping this structure available allows later inheritance layers to target blocks
in the evolving layout.

The explicit doctype remains both a token for rendering and document metadata.
Snapshot edits preserve the receiving document's declaration; inheritance selects
the root layout's declaration. Composition does not infer a document mode from
content. The parser owns that interpretation when no declaration exists.

Each slot belongs to a particular snapshot. Include slots replace insertion points,
block slots apply replacement or prepend/append operations, and mixin slots retain
declarations in the inherited layout. Slots select the contributing content and
its placement; `TokenizedTemplate` creates the changed snapshot, preserves
surrounding content, and merges namespace imports. Further edits use the resulting
snapshot's slots.

Include slots accept only ordinary and filtered include directives. Composition
handles both forms explicitly before replacing their insertion points. A failed
include replaces its whole construct, including a filter header, with diagnosed
damage. A forbidden standalone block similarly discards its bounded body before
includes are expanded, leaving independent siblings available.

Published snapshots remain unchanged, so applying one entry's overrides cannot
alter inputs reused by another entry. This isolation accepts copying costs.
Source access and dependency reporting remain the composer's responsibility.

Once composition is complete, the effective body removes block declarations and
adapts their content to the surrounding layout. `ComposedTemplate` exposes this
resolved body to consumers, which do not need to interpret composition structure.

## Inheritance and include expansion

`TemplateComposer` resolves the parent chain and collects its imports.
`InheritanceComposer` takes the root layout as the starting structure and applies
descendant contributions in ancestor order, preserving operation order within
each layer. It retains top-level mixins and applies named block operations to the
current layout. Changes to that layout determine which targets later operations
can see; introduced blocks become eligible for subsequent operations.

Inheritance precedes include expansion, so includes inside replaced bodies are
never opened. Templates without inheritance proceed directly to their includes.
Included PUG templates follow the same workflow recursively and contribute their
composed content at the include's indentation. They cannot declare a doctype,
including through their root layout: document mode belongs to the including
document. This restriction is checked when inserting either a fresh or cached
fragment, and a rejected fragment never becomes parser input.

Literal and filtered includes contribute captured text without PUG composition.
Filtering itself belongs to rendering; composition captures the filter's source
content while source access is still available.

## Reference validation and reuse

Includes and inheritance share one active reference chain. Inheritance ancestors
remain active while their surviving includes are expanded, allowing validation
across both kinds of relationship. Repeated inclusion in independent branches is
valid. Physical source identity follows normalized full paths and platform case
rules. Sources without physical paths do not participate in dependency tracking,
cycle detection, or caching; their diagnostic names do not establish source identity.

A completed fragment already contains its resolved inheritance and nested
includes. Its reuse would bypass the reference traversal, so `ReferenceValidator`
checks its template dependencies against the current chain. A conflict requires
composition in the current context so the diagnostic identifies the directive
that closes the cycle. Literal dependencies are tracked for source changes but
cannot introduce template cycles.

## State and lifetime

Callers supply the diagnostic bag shared with the surrounding pipeline. Each
composition result retains its own diagnostics and dependencies, and each composer
owns its reference-validation state. It finishes reading required sources before returning,
disposes factory-opened readers even on failure, and leaves a caller-supplied entry
reader open.

The cache shares successful referenced-source tokenization and completed include
fragments, including their literal content. Fragments are independent of insertion
location and model type; each insertion adapts the content without changing the
cached result. Entry templates are always read and composed afresh. Independent
compositions may share a cache concurrently, although simultaneous misses can
duplicate work.

The cache owner must provide unchanged referenced sources for the cache's entire
lifetime, including raw and filtered include content. There is no automatic
invalidation. Runtime compilation uses a compiler-lifetime cache, so changed
sources require a new compiler. Source generation supplies a fresh cache for each
iteration's source snapshot.

Cancellation propagates, including during reuse. Failure or cancellation must
not publish incomplete reusable results or alter existing snapshots; already
completed fragments remain reusable.

## Results and diagnostics

Tokens and embedded C# retain their originating diagnostic document and source
spans through composition and indentation changes. Cache reuse preserves those
identities and contributes distinct imports and transitive dependencies to each
entry. Dependency reporting distinguishes PUG and literal uses of a source and
retains encountered missing sources.

Token availability and validity are distinct. A result with tokens and no errors
is valid; warnings permit success. Lexer errors can accompany available content:
bounded expression errors retain their ordinary tokens, while opaque damage stays
marked as already diagnosed. Inheritance and include expansion preserve this
content, its balanced structure, and one terminal end-of-source token. Neither
erroneous source snapshots nor erroneous composed fragments enter the cache.

Failed includes retain independent surrounding content and allow later includes
to be expanded. Include cycles recover at the reference closing the cycle.
Available included recovery streams contribute their usable content and damage
markers without repeating their diagnostics. Erroneous composed fragments are
not cached.

Invalid inheritance declarations, unavailable parent layouts, inheritance cycles,
and unknown block targets make that fragment unavailable. An including caller
marks its include as damaged and continues; the failed fragment is never
reinterpreted as standalone content. Diagnostics and encountered dependencies
remain available on failure. Imports accompany available content; unavailable
fragments need not retain or propagate imports because they cannot reach lowering
or compilation.
Known explicit declaration metadata remains available after a failure; otherwise
its absence can mean that no declaration was found or that the source could not
be resolved far enough to determine it.
