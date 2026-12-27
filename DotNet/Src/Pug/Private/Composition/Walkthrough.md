# Composition by example

Follow one call to `TemplateComposer.Compose(context, request)` from five input files to the tokens
handed to the parser. Each step shows **who runs**, **what changes**, and **what
content remains**.

The Pug-shaped intermediate listings below are readable views of tokens. The
implementation does not generate intermediate `.pug` files or re-lex those views.
Blank lines and individual layout tokens are omitted from these views.

## 1. The input files

Assume a fresh `CompositionContext`, an empty diagnostic bag, physical paths, and a
source factory that opens the requested file. Use two spaces per indentation level.
For the exact token offsets below, preserve the shown blank lines and end each
file with one LF newline. Offsets are zero-based; ranges `[start, end)` exclude `end`.

```text
example/
|-- page.pug                 Entry
|-- layouts/
|   |-- article.pug          Parent of page
|   `-- base.pug             Root layout
`-- partials/
    |-- card.pug             Included twice
    `-- badge.pug            Included by card
```

**`page.pug`**

```pug
using System.Text
extends layouts/article

prepend content
  h1 Hello

append content
  aside
    include partials/card
```

**`layouts/article.pug`**

```pug
extends base

mixin note(string text)
  p.note= text

block content
  +note("Article")
  include ../partials/card
```

**`layouts/base.pug`**

```pug
doctype html
html
  body
    main
      block content
        include ../partials/unused
```

**`partials/card.pug`**

```pug
using System.Globalization

article.card
  include badge
```

**`partials/badge.pug`**

```pug
span.badge New
```

There is deliberately **no `partials/unused.pug`**. Its include disappears when
`article.pug` replaces the default block, before source access is attempted.
The two namespace imports are present only to make import propagation visible.

```mermaid
flowchart TD
    page["page.pug"] -->|extends| article["layouts/article.pug"]
    article -->|extends| base["layouts/base.pug"]
    article -->|include| card["partials/card.pug"]
    page -->|include inside aside| card
    card -->|include| badge["partials/badge.pug"]
    base -.->|discarded include| unused["partials/unused.pug: never opened"]
```

## 2. Meet the objects and their state

Names such as `page`, `card`, and `badge` in state tables abbreviate their full
physical paths. `{...}` denotes a set; its display order is not significant.

| Type | Lifetime | State to watch |
| --- | --- | --- |
| [CompositionContext](CompositionContext.cs) | Reusable across calls | `SourceFactory`, `ParseOptions`, `Lexer`, `Cache` |
| [CompositionRequest](CompositionRequest.cs) | One source request; cloned for references | `Source`, `Directive`, optional `SourceReader`; shared `Diagnostics` and `ReferenceValidator` |
| [TemplateReference](TemplateReference.cs) (struct) | One source description | Diagnostic document, physical identity, `IsLiteral` |
| [TemplateComposer](TemplateComposer.cs) | One composition of an entry or included Pug fragment | `_declaredDoctype`, `_imports`, `_dependencies`, `_diagnosticCheckpoint` |
| [TokenizedTemplate](TokenizedTemplate.cs) | Immutable source/intermediate snapshot | `Tokens`, `Extends`, `Usings`, `DeclaredDoctypeIndex`, `DeclaredDoctype`, `Includes`, `Blocks`, `TopLevelMixins`, `IndexBoundaries` |
| [BodyIndexer](BodyIndexer.cs) | One indexing operation | Pending/open blocks, current indentation, growing slot lists, `_boundaries`, `IsStable` |
| [InheritanceComposer](InheritanceComposer.cs) | One inheritance chain | `_layers`, a stack of descendant snapshots |
| [BlockSlot](BlockSlot.cs), [MixinSlot](MixinSlot.cs), [IncludeSlot](IncludeSlot.cs) (structs) | Belong to a particular snapshot | Owner, token positions, declaration, placement information |
| [ReferenceValidator](ReferenceValidator.cs) | Shared by a top-level request and its child requests | `_references`, the active template chain |
| [CompositionCache](CompositionCache.cs) | Owned by `CompositionContext` | `_sources`: tokenized sources; `_fragments`: finished includes |
| [ComposedTemplate](ComposedTemplate.cs) | Returned result | Effective tokens, imports, diagnostics, dependencies, doctype, validity |

The three collections that are easy to confuse:

| Collection | Example halfway through the call | What it answers |
| --- | --- | --- |
| Active references | `[page, article, base, card]` | Would the next reference make a cycle **right now**? |
| A worker's dependencies | `{page, article, base}` for the entry worker before card returns | Which physical sources has **this result** encountered? |
| Cache | Tokenized `article`, `base`, `card` | What can a later operation reuse? |

## 3. Enter composition and tokenize the entry

`TemplateComposer.Compose(context, request)` creates a worker and opens a reference
scope. `TryResolveLayout` calls `TryLoadLayer` for the entry. This records the
dependency, checks the active references and calls `TryTokenizeSource`.

| State | Before | After entry tokenization |
| --- | --- | --- |
| Root request | `Source = page`, `Directive = null`, `SourceReader = null` | Same request |
| Active references | `[]` | `[page]` |
| Entry worker `_dependencies` | `{}` | `{page}` |
| Entry worker `_imports` | `{}` | `{System.Text}` |
| Entry worker `_diagnosticCheckpoint` | Captures `0` at construction | Still `0` |
| Local `template` in `TryResolveLayout` | Not assigned | Snapshot of `page` |
| Cache | Empty | Still empty: entry tokenization is not cached |

`TryOpenSource` opens `page.pug`. The `TokenizedTemplate` constructor consumes
`Lexer.Tokenize` at indentation offset zero and feeds retained tokens into a
`BodyIndexer`. The reader is disposed when tokenization finishes.

The entry snapshot contains:

| Property | Value |
| --- | --- |
| `Extends` | Directive for `layouts/article` |
| `Usings` | `{System.Text}` |
| `Tokens` | The `prepend content` and `append content` declarations and bodies, layout tokens, terminal `EosToken` |
| `Blocks` | Two operation slots: `content / Prepend`, `content / Append` |
| `Includes` | One slot: `partials/card`, inside `aside` |
| `TopLevelMixins` | Empty |
| `Tokens.Count`, `IndexBoundaries` | `16`, `[0, 7, 15]` |
| `DeclaredDoctype` | `null` |
| `Diagnostics`, `IsValid` | `[]`, `true` |

`using` and the valid leading `extends` become snapshot metadata; they are removed
from the body token stream. The include is indexed but **not opened yet**.

One small `BodyIndexer` trace, for the entry's `prepend content`:

| Token encountered | Indexer state change |
| --- | --- |
| `BlockToken(content, Prepend)` | Add a block slot and set `_hasPendingBlock` |
| Opening `IndentToken`, width `2` | Set the last slot's `BodyIndentationWidth` to `2`, push its index onto `_openBlocks`, and clear `_hasPendingBlock` |
| Tokens for `h1 Hello` | Keep scanning the body |
| Closing `OutdentToken`, width `0`, at index `6` | Set the slot's exclusive `EndIndex`; pop the open block; append boundary `7` |
| Closing the final append block at index `14` | Append boundary `15`; `_boundaries` is now `[0, 7, 15]` |
| `EosToken` at index `15` | No new boundary: EOS is not a `LayoutToken` |
| End of tokenization | `Build()` publishes the slot lists and boundaries; this indexer is finished |

Slot indices count **tokens**, not lines or characters. A block slot records both
its complete declaration range and the body range inside its indentation envelope.

### What does an index boundary mean?

Boundary `7` means: **a fresh indexer can resume at token 7 without knowing the
structure before it**. It is the position after token 6, not a token of its own.

```text
IsStable = _atTopLevel
           && !_hasPendingBlock
           && _openBlocks.Count == 0
           && !_inMixin
```

`BodyIndexer` starts `_boundaries` at `[0]`. After an `Add(token, index)` leaves it
stable, it appends `index + 1`. A newline inside an indented body or a blank
line before a block or mixin body leaves the indexer unstable.

An outdent to zero leaves the mixin open through any following `else if` or
`else` branches. The parser matches them to their owners and reports unmatched
branches. The next unrelated top-level statement or end of input closes the
mixin. Index reuse can resume once the indexer reaches a stable boundary.

| Source snapshot, when tokenized | `Tokens.Count` | `IndexBoundaries` |
| --- | --- | --- |
| `page` | `16` | `[0, 7, 15]` |
| `article` | `15` | `[0, 14]` |
| `base` | `17` | `[0, 2, 16]` |
| `card` | `7` | `[0, 6]` |
| `badge` | `6` | `[0, 5]` |

Header extraction calls `ResetPreamble()` when it discards leading tokens, resetting
boundaries to `[0]` as well. No boundary keeps an offset into the discarded preamble.

## 4. Walk upward: page → article → base

For each `extends`, `TryResolveLayout` pushes the current snapshot onto
`InheritanceComposer._layers` and derives a parent request. It calls
`TryLoadLayer` again, replacing the local `template` with the parent snapshot.

| Moment | Layers, bottom → top | Local `template` | Active references | Entry dependencies |
| --- | --- | --- | --- | --- |
| Start | `[]` | `page` | `[page]` | `{page}` |
| Resolve `page extends article` | `[page]` | `article` | `[page, article]` | `{page, article}` |
| Resolve `article extends base` | `[page, article]` | `base` | `[page, article, base]` | `{page, article, base}` |

`TryLoadLayer` adds each layer's imports and records its declared doctype.
Only `page` declares an import here, so the worker keeps `System.Text` as it
loads `article` and `base`. The doctype comes from the last layer loaded
successfully, even if applying the block operations later fails.

| Other state | After reaching base |
| --- | --- |
| `template.Extends` | `null`: stop walking upward |
| `_declaredDoctype` | The `html` declaration from `base` |
| `template.IndexBoundaries` | `[0, 2, 16]` from the original base snapshot |
| Cache `_sources` | Original tokenized snapshots of `article` and `base` |
| Cache `_fragments` | Empty |
| Number of `TemplateComposer` workers so far | **One**: parents are loaded by the entry's worker |

Paths resolve from the **directive token's original document**:

| Directive | Referring file | Resolved file |
| --- | --- | --- |
| `extends layouts/article` | `page.pug` | `layouts/article.pug` |
| `extends base` | `layouts/article.pug` | `layouts/base.pug` |

Child requests share the diagnostic bag, cancellation token, and reference
validator. They replace `Source` and `Directive` and clear `SourceReader`.

## 5. Walk downward: apply article, then page

**Runs:** `InheritanceComposer.TryCompose` → `MixinSlot.Prepend` and
`BlockSlot.Apply` → `TokenizedTemplate.ReplaceRange`.

The layer stack yields **article first, page second**. Within each layer, top-level
mixins are retained first, then top-level block operations run in source order.
The layout's doctype stays ahead of the mixins so the parser knows the document
mode when it checks their bodies. Without a doctype, insertion starts at index zero.

| Operation | Content of the root layout's `block content`, in order |
| --- | --- |
| Starting base body | `include ../partials/unused` |
| Article: retain `mixin note` | The mixin follows the doctype and leaves the block body unchanged |
| Article: replace `content` | `+note("Article")`; `include ../partials/card` |
| Page: prepend `content` | `h1 Hello`; `+note("Article")`; `include ../partials/card` |
| Page: append `content` | `h1 Hello`; `+note("Article")`; `include ../partials/card`; `aside { include partials/card }` |

The current snapshot now looks like this:

```pug
doctype html
mixin note(string text)
  p.note= text

html
  body
    main
      block content
        h1 Hello
        +note("Article")
        include ../partials/card
        aside
          include partials/card
```

The include spellings above retain their originating files. The first resolves
relative to `layouts/article.pug`; the second resolves relative to `page.pug`.
Both identify the same `partials/card.pug`.

| State | After inheritance |
| --- | --- |
| `template.Blocks` | One target declaration: base's `content` |
| `template.Includes` | Two surviving card includes, in token order |
| `template.TopLevelMixins` | `note` |
| `template.Tokens.Count`, `template.IndexBoundaries` | `36`, `[0, 2, 35]` |
| `template.Usings` | Empty. The base layout declares no imports. |
| Entry worker `_imports` | `{System.Text}` |
| Active references | Still `[page, article, base]` |
| Dependencies | Still `{page, article, base}` |
| `unused.pug` | No remaining slot, no source access, no dependency, no diagnostic |

### What actually changes when a slot applies an edit?

```text
old snapshot T0 + slot owned by T0 + contributing token slice
                         |
                         v
             TokenizedTemplate.ReplaceRange
                         |
                         v
new snapshot T1 = retained prefix + inserted tokens + retained suffix
```

| Piece | Change |
| --- | --- |
| `TryResolveLayout` | Returns the resulting snapshot through `layout` if inheritance succeeds |
| `InheritanceComposer.TryCompose` local `template` | Reassigned after each individual mixin/block edit |
| Existing snapshots, including cached sources | Remain unchanged |
| Slots in the new snapshot | Bound to the new owner and updated token positions |
| `BodyIndexer` | Reindexes the affected structural region; unchanged prefix/suffix metadata can be copied |
| `IndexBoundaries` | Copy prefix offsets, rebuild offsets in the rescan window, shift suffix offsets by the token-count difference |
| Imports | Unchanged. The snapshot keeps the receiving source's own imports. |
| Source locations | Retain the source file and span of the original tokens |

**Use a slot from the current snapshot for the next edit.** An old slot still
describes its old owner. The root block declaration survives its body replacement
so the page's later prepend and append can find it.

### Watch boundaries change with the inheritance edits

| Current snapshot | `Tokens.Count` | `IndexBoundaries` |
| --- | --- | --- |
| Base | `17` | `[0, 2, 16]` |
| After prepending `mixin note` | `24` | `[0, 2, 23]` |
| After article replaces `content` | `26` | `[0, 2, 25]` |
| After page prepends `h1 Hello` | `30` | `[0, 2, 29]` |
| After page appends `aside` | `36` | `[0, 2, 35]` |

The seven mixin tokens start at boundary `2`, just after the doctype's newline.
The indexer keeps the mixin open for a possible branch until it sees `html` at
index `9`. The next stable boundary is at offset `23`, just after the closing
outdent of `html`. Later body edits keep `[0, 2]` and rebuild that closing boundary.

In the last row, those offsets mean:

```text
0                 2                                                 35
| doctype html NL | mixin note ...    html ... final Outdent(0)     | EOS
```

There are **no reusable boundaries inside `html`**, even between sibling elements.
The indexer must retain that subtree's indentation and any open block state.

The new-snapshot constructor maintains the boundary array alongside the slots:

| Stage | Operation |
| --- | --- |
| Find rescan start | Last old boundary at or before the edit start |
| Find initial rescan end | First old boundary at or after the edit end; fall back to old token count |
| Copy prefix | `CopyPrefix` retains boundaries `<= windowStart` |
| Rescan | `Add` rebuilds slots and boundaries through `sourceWindowEnd + delta` |
| Check structural state | If still unstable and an old suffix remains, extend to the next old boundary and continue |
| Copy suffix | `CopySuffix` shifts old boundaries `> sourceWindowEnd` by `delta` |
| Publish | `Build()` supplies the new snapshot's slots and `IndexBoundaries` |

Here `delta = new token count - old token count`. The boundary at the suffix join
is not copied twice: rescanning supplies it when stable. If rescanning reaches the
old end of source, it stops even without a stable boundary; no suffix remains.

## 6. Expand the first card include

`ComposeIncludes` selects `template.Includes[0]` from the current snapshot.
For card, `ComposeTemplateInclude` calls `ComposeFragment`.

The fragment cache misses. `ComposeFragment` calls `Compose`, creating a **new
`TemplateComposer` for card**, with its own snapshot, dependencies, and checkpoint.

| Event | Active references | Card worker dependencies | Entry worker dependencies |
| --- | --- | --- | --- |
| Before card | `[page, article, base]` | Worker not created | `{page, article, base}` |
| Enter card | `[page, article, base, card]` | `{card}` | Unchanged |
| Tokenize card | Same | `{card}` | Unchanged |
| Enter nested badge | `[page, article, base, card, badge]` | Still `{card}` | Unchanged |
| Badge returns; card merges its dependencies | `[page, article, base, card]` | `{card, badge}` | Unchanged |
| Card returns; entry merges its dependencies | `[page, article, base]` | Finished with `{card, badge}` | `{page, article, base, card, badge}` |

Badge has a third worker, whose dependency set is just `{badge}`. Each worker's
`BeginScope()` restores the active-reference chain to its entry checkpoint on exit.
**Returning removes active references; it does not remove result dependencies.**

Card has no `extends` and no named blocks, so it proceeds to its include. Badge
also has no inheritance or includes. Their completed bodies are:

```text
badge result:                 card result:

span.badge New                article.card
                                span.badge New
```

| Cache store | Newly available after card finishes |
| --- | --- |
| `_sources` | `card` with its unresolved badge include; `badge` |
| `_fragments` | Finished `badge`; finished `card` with badge already inserted |

Card's intermediate `TokenizedTemplate` changes from `7` tokens with boundaries
`[0, 6]` to `11` tokens with boundaries `[0, 10]` when badge is inserted.
Its returned `ComposedTemplate` carries the effective tokens, not the slot indexes
or boundary array.

Card's `ComposedTemplate` has `Usings = {System.Globalization}`,
`Dependencies = {card, badge}`, `DeclaredDoctype = null`, `Diagnostics = []`, and
`IsValid = true`. It contains no page, article, or base dependency.

## 7. Insert card; then reuse it inside aside

`ComposeTemplateInclude` passes card's tokens to `IncludeSlot.Replace`.
`ReplaceBody` inserts the body through `TokenizedTemplate.ReplaceRange`.

The entry worker collects imports only from fragments it inserts. A fragment
with recoverable errors can still contribute imports. A fragment that declares
a doctype or has no available tokens contributes none.

| First insertion effect | State afterward |
| --- | --- |
| Replace the first include token with card's body | One include remains: the one inside `aside` |
| Adapt indentation from card's zero-offset body | Card is placed inside the current `block content` |
| Exclude card's terminal `EosToken` from insertion | The receiving snapshot keeps its own terminal EOS |
| Entry worker adds card's imports to `_imports` | `{System.Text, System.Globalization}` |

### Exact rescan for the first card insertion

The receiving snapshot has `36` tokens and boundaries `[0, 2, 35]`.
Its first include is token `23`. Card supplies `10` tokens after excluding its EOS.

| Calculation / action | Value |
| --- | --- |
| Replace include range | `[23, 24)` |
| `delta` | `10 - 1 = +9` |
| `windowStart` | `2`, the last old boundary `<= 23` |
| `sourceWindowEnd` | `35`: first old boundary `>= 24` |
| Copied prefix boundaries | `[0, 2]` |
| New tokens to reindex | `[2, 44)` because `35 + 9 = 44` |
| Boundary produced at the closing `Outdent(0)` | `44` |
| Old suffix | EOS at `35` moves to `44`; there are no later boundaries to copy |
| New snapshot | `45` tokens, `IndexBoundaries = [0, 2, 44]` |

This edit reuses the doctype prefix and rescans the mixin and the **whole
`html` subtree**. The original snapshot keeps `[0, 2, 35]`.

The loop takes the first include slot from the **new** snapshot. This time:

```text
ComposeFragment(card)
  -> find cached finished card
  -> CanReuseFragment checks {card, badge}
     against active [page, article, base]
  -> no overlap: return cached card
  -> merge dependencies and imports into entry
  -> IncludeSlot.Replace inserts card inside aside
```

| Second insertion | Result |
| --- | --- |
| New card or badge worker? | No |
| Open card or badge again? | No |
| Add card/badge to the active chain? | No: reuse checks their dependencies instead |
| Duplicate dependency or import entries? | No: sets retain distinct entries |
| Change the cached fragment's indentation? | No: insertion adapts a token slice |
| Remaining `template.Includes` | Empty |

The second include has moved from token `27` to `36`. Replacing `[36, 37)` with
the same ten card tokens adds another nine tokens. The indexer rescans `[2, 53)`,
resulting in `54` tokens and `IndexBoundaries = [0, 2, 53]`. Fragment reuse still requires
updating the receiving snapshot's indexes.

The two insertions use the same fragment at different indentation widths:

| Content | Cached fragment | First insertion | Insertion inside aside |
| --- | --- | --- | --- |
| `article.card` | Width `0` | Width `8` | Width `10` |
| `span.badge New` | Width `2` | Width `10` | Width `12` |

These are effective nesting widths while the `block content` wrapper still
exists. Original source spans are preserved; source columns are not rewritten.

## 8. Remove block wrappers and return the result

`TemplateComposer.CreateResult` calls `TokenizedTemplate.GetBody` on the snapshot
returned by `ComposeIncludes`. `GetBody` removes the `block content` declaration
and its extra indentation level, moving its contents from width `8` to width
`6`. Nested content moves by the same `-2` offset.

The final token stream has this readable Pug equivalent:

```pug
doctype html
mixin note(string text)
  p.note= text

html
  body
    main
      h1 Hello
      +note("Article")
      article.card
        span.badge New
      aside
        article.card
          span.badge New
```

| `ComposedTemplate` property | Final value |
| --- | --- |
| `Tokens` | Effective body shown above, including layout tokens and one terminal `EosToken` |
| `Usings` | `{System.Text, System.Globalization}` |
| `Dependencies` | `{page, article, base, card, badge}`, all non-literal |
| `DeclaredDoctype` | The original `html` token from `base.pug` |
| `Diagnostics` | `[]` |
| `IsValid` | `true` |

The entry's reference scope is disposed before the result reaches the caller:
`[page, article, base] → []`. `GetBody` does not erase slots from the immutable
snapshot; the returned effective token list is separate from that structure.
Here the snapshot retains `54` tokens and `IndexBoundaries = [0, 2, 53]`.
The effective body has `51` tokens. `ComposedTemplate` exposes no `IndexBoundaries`.
The parser consumes tokens and does not perform snapshot edits.

**Composition stops here.** The parser still needs to build the AST. The mixin
declaration and call remain tokens; composition does not execute `note`, evaluate
C# expressions, or render HTML.

## 9. Replay the whole call using only state changes

| Order | Source access / operation | `_sources` after event | `_fragments` after event |
| --- | --- | --- | --- |
| 1 | Open/tokenize `page` | `{}` | `{}` |
| 2 | Open/tokenize `article` | `{article}` | `{}` |
| 3 | Open/tokenize `base` | `{article, base}` | `{}` |
| 4 | Apply article, then page | Same | Same |
| 5 | Open/tokenize first `card` | `{article, base, card}` | `{}` |
| 6 | Open/tokenize/finish `badge` | `{article, base, card, badge}` | `{badge}` |
| 7 | Finish first `card` | Same | `{badge, card}` |
| 8 | Reuse card for second include | Same | Same |
| 9 | Flatten blocks; return entry | Same | Same |

**Actual file opens:** `page → article → base → card → badge`.

For a second call with a fresh request and diagnostic bag but the **same context**:

| Work | What happens |
| --- | --- |
| Entry | Open and tokenize `page` again |
| Parents | Reuse tokenized `article` and `base`; apply inheritance again |
| Both card includes | Reuse the finished card fragment after reference validation |
| Active references, dependencies and imports | Built afresh for this call |
| File opens | Only `page` |

Referenced sources must stay unchanged for the context's lifetime. There is no
automatic cache invalidation. Cache keys use normalized physical identity and the
diagnostic document name; the short names above only make the tables readable.

## 10. Change one line: see the failure state

Use a **fresh context** for each variation, so the original successful fragments
cannot hide an edited input.

### A. Badge includes card: a cycle

Replace `partials/badge.pug` with:

```pug
span.badge New
include card
```

| Event | State / result |
| --- | --- |
| Reach the new include | Active chain is `[page, article, base, card, badge]` |
| Try to enter card | Record the attempted dependency; validator finds card already active |
| Diagnostic | Cycle `card.pug → badge.pug → card.pug`, located at badge's `include card` |
| Inner card result | `Tokens = null`; failed dependency and diagnostic retained |
| Badge replaces failed include | Existing `span.badge New` survives; the include becomes diagnosed damage |
| Outer card and page | Receive available recovery tokens, dependencies, and the diagnostic |
| Finished-fragment cache | Neither erroneous badge nor erroneous card is stored |
| Page's second card include | Traverses again; it cannot reuse a successful fragment |
| Final entry | Tokens are available, but `IsValid = false`; two cycle diagnostics, one from each traversal |

Successful tokenization snapshots can still be reused. A later composition error
does not retroactively make their original lexical snapshots invalid.

The shared bag has one diagnostic before the second card traversal. That new
worker captures `_diagnosticCheckpoint = 1`, so its result contains only the new
diagnostic. The entry's checkpoint is `0`, so its result contains both.

### B. Rename the page's `append content` to `append missing`

| Event | State / result |
| --- | --- |
| Apply page's last operation | No block named `missing` exists in the current layout |
| Diagnostic | Unknown block at the page's operation |
| `InheritanceComposer.TryCompose` | Reports all unknown blocks and returns `false` with `layout = null` |
| `TryResolveLayout` | Passes that result back to the entry worker |
| Includes | Never expanded; neither card nor badge is opened |
| Final entry | `Tokens = null`, `IsValid = false`, doctype `html`, imports `{System.Text}`, dependencies `{page, article, base}` |

Two distinct failure outcomes: a failed include can leave surrounding content
available; failed inheritance makes that fragment's body unavailable.

## 11. A separate branch: literal and filtered includes

Replace `include badge` in `card.pug` with `include badge.txt`, with this extra file:

**`partials/badge.txt`**

```text
<b>New</b>
```

| Stage | Ordinary `include badge.txt` | `include:markdown badge.txt` |
| --- | --- | --- |
| Request | `IsLiteral = true` | `IsLiteral = true`, even for a `.pug` path |
| Worker | `TemplateComposer.ComposeLiteralInclude` | Same method |
| Source reading | Capture the complete text and its source span | Same |
| Token construction | `IncludeSlot.ReplaceLiteral` | Same method |
| Lexer / recursive composition for this file | Neither | Neither |
| Active references | No literal reference pushed | No literal reference pushed |
| Dependencies | Add badge.txt as a literal dependency | Same |
| Inserted content tokens | `PipeToken` + literal `TextInterpolationToken` | `StartPipelessTextToken` + literal `TextInterpolationToken`; retain filter header |
| Later behavior | Output raw text | Rendering applies the configured filter |

`ReplaceLiteral` inserts both tokens and leaves the receiving template's
end-of-source token in place. The cache stores the completed card fragment,
including the captured text, so the second insertion reuses it. The literal
file has no separate entry in `_sources` or `_fragments`.

## 12. Useful debugger stops for this example

| Breakpoint | Inspect |
| --- | --- |
| `TemplateComposer.TryResolveLayout`, after the first `TryLoadLayer` | `template.Extends`, `template.Blocks`, `template.IndexBoundaries`, `_dependencies` |
| `TemplateComposer.TryResolveLayout`, before `inheritance.TryCompose` | `template` is base and `inheritance._layers` contains page and article |
| `InheritanceComposer.TryCompose`, after each `Apply` | Local `template`; watch block body and include slots change |
| `TemplateComposer.ComposeIncludes`, start of each iteration | `template.Includes[0]`, especially its `Owner` and source document |
| `TokenizedTemplate` new-snapshot constructor | `delta`, `windowStart`, `sourceWindowEnd`, `tokenIndex`, `indexer.IsStable`, resulting `_indexBoundaries` |
| `TemplateComposer.ComposeFragment` | First card misses `_fragments`; second card hits |
| `ReferenceValidator.TryAddReference` | `_references` grows through parent loading and nested includes |
| `TemplateComposer.CreateResult` | `template`, `_declaredDoctype`, `_imports`, `_diagnosticCheckpoint`, `_dependencies` |

With the unmodified files, there are three `TemplateComposer` workers: entry, first
card, and badge. There is one shared `ReferenceValidator` and one reusable
`CompositionContext` throughout the call.
