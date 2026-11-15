# Template Composition Design

Composition resolves PUG includes and inheritance before parsing. A successful
composition supplies a complete token stream together with namespace imports,
the explicit document declaration, diagnostics, and dependencies. Eager composition
lets the parser and AST lowerer work independently of source readers and file I/O.
Runtime compilation and source generation share this behavior through caller-supplied
source access. The [composition walkthrough](Walkthrough.md) follows a complete
call with concrete inputs, intermediate content, and state changes.

## Key components

| Component | Purpose |
| --- | --- |
| [TemplateCompositionContext](TemplateCompositionContext.cs) | Owns the source factory, parsing options, configured lexer, and cache shared across compositions of a stable source snapshot. |
| [CompositionRequest](CompositionRequest.cs) | Carries the resolved source, derives requests for referenced sources, opens readers on demand, reports source-access failures, and shares traversal state. |
| [TemplateReference](TemplateReference.cs) | Describes a source's diagnostic document, physical identity when available, and template or literal usage. |
| [TemplateComposer](TemplateComposer.cs) | Loads and tokenizes sources, applies cache reuse, and composes one source's subtree with its own snapshot, dependencies, and result diagnostics. |
| [TokenizedTemplate](TokenizedTemplate.cs) | Holds an immutable template snapshot with its composition structure and namespace imports. |
| [IncludeSlot](IncludeSlot.cs), [BlockSlot](BlockSlot.cs), [MixinSlot](MixinSlot.cs) | Connect template content to include, block, and mixin composition operations. |
| [InheritanceComposer](InheritanceComposer.cs) | Combines a root layout with descendant block operations and retained mixins. |
| [ReferenceValidator](ReferenceValidator.cs) | Owns the active reference chain and validates references and fragment reuse against it. |
| [ComposedTemplate](ComposedTemplate.cs) | Carries available content, diagnostics, imports, and dependencies to downstream consumers. |
| [TemplateCompositionCache](TemplateCompositionCache.cs) | Reuses tokenized sources and completed include fragments within a stable source snapshot. |

## Workflow

```mermaid
flowchart TD
    entry["Entry document: path or reader"] --> read["TemplateComposer: load and tokenize entry and parents"]
    context["TemplateCompositionContext: shared source access, lexer, and cache"] -.-> read
    factory["Caller-supplied source factory"] --> read
    cache["TemplateCompositionCache"] -.->|Tokenized referenced sources| read
    read -->|TokenizedTemplate snapshots| inheritance["TemplateComposer / InheritanceComposer: combine layout and descendant contributions"]
    inheritance --> includes["TemplateComposer: expand surviving includes"]
    includes -->|Included PUG template| read
    cache -.->|Completed fragments| includes
    validator["ReferenceValidator: active dependency chain"] -.-> read
    validator -.-> includes
    includes --> body["Produce the effective template body"]
    body --> result["ComposedTemplate: tokens, imports, diagnostics, dependencies"]
    result --> consumers["Parser or source generator"]
```

The input identifies the entry document and supplies source access and C# parsing
options. The context shares a lexer configured from those options across the
entry and all referenced PUG sources. `TemplateComposer`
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
declarations in the inherited layout. `TokenizedTemplate` produces a new snapshot
with the contributed content and imports; further edits use that snapshot's slots.
The walkthrough traces [snapshot edits and structural reindexing](Walkthrough.md#what-actually-changes-when-a-slot-applies-an-edit).

Include slots accept only ordinary and filtered include directives. Composition
handles both forms explicitly before replacing their insertion points. A failed
include replaces its whole construct, including a filter header, with diagnosed
damage. A forbidden standalone block similarly discards its bounded body before
includes are expanded, leaving independent siblings available.

Published snapshots remain unchanged, so applying one entry's overrides cannot
alter inputs reused by another entry. This isolation accepts copying costs.
Source access and dependency reporting remain composition responsibilities.

Once composition is complete, the effective body removes block declarations and
adapts their content to the surrounding layout. `ComposedTemplate` exposes this
resolved body to consumers, which do not need to interpret composition structure;
see the walkthrough's [final body and result](Walkthrough.md#8-remove-block-wrappers-and-return-the-result).

## Inheritance and include expansion

`TemplateComposer` resolves the parent chain through source-specific requests and
collects its imports.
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
content while source access is still available. The walkthrough compares
[literal and filtered includes](Walkthrough.md#11-a-separate-branch-literal-and-filtered-includes).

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

`TemplateCompositionContext` holds reusable resources without performing composition.
Each top-level `CompositionRequest` supplies a source reference, an optional reader,
diagnostics, and cancellation, and owns reference validation shared with its child
requests. `TemplateComposer` owns traversal and cache policy, using a separate
worker for each included PUG fragment. The walkthrough's
[object and state overview](Walkthrough.md#2-meet-the-objects-and-their-state)
distinguishes these lifetimes and collections.

Requests identify sources even for anonymous entries. Child requests carry the
resolved source and its originating include or inheritance directive while sharing
the top-level traversal state. Source-access failures are reported at that
directive, or at the document start for a root request. Sources are opened on demand
after applicable cache and cycle checks, using the context's factory unless the
caller supplied an entry reader.
Independent requests may share a context concurrently with separate diagnostic
bags and readers and a source factory that supports concurrent calls. Request
clones share their mutable session state and must not run concurrently.

Each source composition owns its evolving snapshot, diagnostics, and dependencies.
Nested results contribute dependencies to their caller even on failure, while
remaining independent of earlier siblings and enclosing sources. The walkthrough
traces these [nested composition handoffs](Walkthrough.md#6-expand-the-first-card-include).
Composition finishes reading required sources before returning,
disposes factory-opened readers even on failure, and leaves a caller-supplied entry
reader open.

The cache shares successful referenced-source tokenization and completed include
fragments, including their literal content. Fragments are independent of insertion
location and model type; each insertion adapts the content without changing the
cached result. Entry templates are always read and composed afresh. Independent
compositions share the context's cache, although simultaneous misses can
duplicate work. The walkthrough's [cache replay](Walkthrough.md#9-replay-the-whole-call-using-only-state-changes)
shows what a later call reuses.

The context owner must provide unchanged referenced sources for the context's entire
lifetime, including raw and filtered include content. There is no automatic
invalidation. Runtime compilation uses a compiler-lifetime cache, so changed
sources require a new compiler. Source generation supplies a fresh context for each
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
be resolved far enough to determine it. The walkthrough contrasts
[include-cycle recovery and inheritance failure](Walkthrough.md#10-change-one-line-see-the-failure-state).
