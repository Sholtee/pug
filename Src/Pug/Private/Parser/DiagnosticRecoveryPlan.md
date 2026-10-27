# Parser Diagnostic Accumulation and Recovery Plan

Status: tasks 1–3 implemented and validated; tasks 4 and 5 pending. This document records
the agreed contracts and remaining work. [Design.md](Design.md) describes the
existing parser.

## Objective

Collect useful diagnostics across lexing, composition, and parsing in one run,
using conservative recovery to continue through independent content.

The composer should provide tokens even when lexer or composition errors have
occurred, whenever meaningful content remains available. The key distinction is
**available for further diagnosis** versus **valid for compilation**. Errors must
not automatically prevent diagnostic parsing, but they must prevent lowering and
successful compilation.

## Agreed scope

- **Preserve usable composition content.** Lexer errors should not discard the
  whole template. A local composition failure should allow diagnosis of
  independent surrounding content and subsequent references where their meaning
  remains reliable. Preserve diagnostics, source locations, and encountered
  dependencies, including missing sources. Preserve imports with available content.
- **Accumulate parser diagnostics.** Record source errors in `DiagnosticBag` and
  resume at trustworthy structural boundaries. Recovery must make progress,
  respect nesting, and honor cancellation.
- **Respect upstream damage.** Ordinary tokens containing diagnosed expression
  errors remain available for structural parsing. Opaque damaged regions must
  not produce another diagnostic merely because the parser encounters them.
  Continue finding independent errors without routinely cascading from known
  damage.
- **Provide one combined diagnostic outcome.** Preserve diagnostic origins,
  severity, and locations, with deterministic ordering. Diagnostic ownership and
  ordering are described below.
- **Stop before lowering when errors exist.** Recovered content is diagnostic
  input. It must not become a successful compilation through omitted or repaired
  content. Warnings continue to permit success.
- **Preserve valid-input behavior.** Existing composition semantics, AST output,
  source mapping, cancellation, ownership, and cache guarantees still apply.

## Outside this phase

- Reporting every possible error. Damaged structure can make dependent content
  uninterpretable; useful continuation through independent content is the goal.
- Aggressive repair, invented constructs, speculative alternative parses, or
  reconstruction of ambiguous inheritance.
- A consumer-facing partial AST, editor support, or lowering incomplete trees.
  The parser may retain incomplete internal work only to continue diagnosis.
- Continuing into C# semantic analysis to collect type or name-resolution errors
  after PUG errors.
- Caching erroneous tokenized sources or composed fragments in the composition
  cache. Keep the existing successful-results-only policy for this phase.
- Unrelated parser or composer refactoring and speculative optimization.

## Recovery boundaries and tradeoffs

A failed include usually has a local boundary. An unavailable parent layout can
prevent determination of the effective document. Preserve content only where it
remains independently meaningful; do not reinterpret the child as a standalone
template and report misleading parser errors. An unreadable entry source cannot
provide meaningful tokens.

Providing tokens after errors therefore means providing a structurally bounded
recovery stream when meaningful content exists. It does not require a complete
effective document after every failure. The contracts below define the recovery
boundaries for the remaining implementation tasks.

Invalid inputs will intentionally do more work because processing continues to
find additional diagnostics. Conservative recovery should bound that work and
limit misleading follow-on errors. Avoid introducing speculative parsing or
unnecessary allocations into the successful path; measure relevant costs rather
than claiming unmeasured performance improvements.

The central acceptance scenario is a template with a failed include and a
separate parser error later: both errors are reported in one run, the failed
include does not produce redundant parser complaints, and lowering does not run.

## Recovery contracts

These contracts govern the remaining implementation tasks. Keep them here until
implemented; current module design documents must describe existing behavior.

### Availability and structure

| Composition state | Tokens | Diagnostics | Next step |
| --- | --- | --- | --- |
| Valid | Available | No errors; warnings allowed | Normal parsing |
| Recoverable | Available | Errors present | Diagnostic parsing |
| Unavailable | Absent | Errors present | Report collected diagnostics |

These states derive from availability and diagnostics; a separate enum is not
required. An empty template is available. Valid composition does not guarantee
valid parser grammar. Every outcome retains diagnostics and encountered
dependencies, including missing sources. Imports accompany available content;
unavailable fragments need not preserve or propagate their imports because they
cannot reach lowering or compilation.

Available streams preserve source identities and spans, balanced structural
indentation, and exactly one terminal end-of-source token. No unresolved
composition directives reach the parser. Bounded expression errors retain their
ordinary tokens; opaque damage uses `ErrorToken`, including bounded composition
failures. A marker identifies already-diagnosed damage and produces no additional
diagnostic by itself. A damaged required body must remain distinguishable from
an absent body.

### Composition boundaries

Failed PUG, literal, or filtered includes mark the affected include construct as
damaged and allow independent surrounding content and later includes to continue.
Included recovery streams remain usable. An include cycle is diagnosed at the
reference closing the cycle and recovered at that include boundary.

A named block where inheritance is not allowed is diagnosed and its bounded
construct marked as damaged; independent siblings remain available. Never expand
includes in discarded bodies or discover dependencies by traversing those bodies.

### Unavailable inheritance

An invalid inheritance declaration, including a misplaced or duplicate `extends`,
makes the affected template fragment unavailable. Do not choose between parent
declarations or retain an earlier valid declaration as a recovery interpretation.
An unavailable parent layout or an inheritance cycle has the same outcome.

An unknown block target also makes the fragment unavailable. The composer reports
the missing-block diagnostic; it does not produce a recovery stream by skipping
the failed operation. This sacrifices further parser diagnostics within the
fragment to keep recovery simple and avoid follow-on errors from a changed layout.

Do not reinterpret the child as a standalone template or expand includes from an
unavailable fragment.

This boundary applies to the affected fragment. If it is the entry template,
diagnostic parsing cannot proceed. If it was requested by an include, the caller
can mark that include as damaged and continue through independent surrounding
content without reporting the same inheritance failure again.

### Parser recovery

Recover within a known body when its owner remains trustworthy; otherwise abandon
the affected construct. Dependent branches such as `else` and `when` must not be
reinterpreted as independent statements after their owner fails. Leave enclosing
block boundaries for their owner to consume. Recovery must advance, unwind to an
enclosing boundary, or finish, while honoring cancellation.

Suppress complaints caused by known damage, without blanket suppression of later
independent errors. Rejected doctypes must not change document state, and skipping
damaged root content must not make a later `html` element the original first node
for doctype inference.

### Diagnostics and parser outcome

Keep published composition diagnostics unchanged. The caller supplies a
`DiagnosticBag` containing upstream diagnostics exactly once; the parser appends
grammar and construct-specific diagnostics as they are discovered. Preserve
upstream discovery order, origin, severity, and location.
Composition supplies the effective root declaration before element parsing;
void-content checks therefore use the declared mode regardless of the output
declaration's position. Completed elements remain diagnosable when recovery later
abandons their enclosing construct. Lowering consumes only validated documents.
Each stage owns its errors; cache reuse preserves per-traversal reporting without
duplicate merging or global deduplication.

The internal parse outcome is a nullable `Document` with combined diagnostics in
the caller's bag. A document is available only after complete parsing with no errors
from any stage; warnings permit success. Runtime compilation translates failure
into `SourceException`; source generation reports the same diagnostics directly.
No erroneous outcome reaches lowering or successful-result composition caches.

Cancellation and internal invariant failures propagate; recovery handles recognized
source failures rather than broadly catching arbitrary exceptions.

## Existing lexer recovery and composition

The lexer already supplies the recovery representation needed by composition:

- Malformed expressions can remain in ordinary tokens when their boundaries are
  reliable. Composition does not interpret their C# syntax.
- `ErrorToken` represents damaged source and nested content skipped by the lexer.
  That content is covered by its source span, rather than exposed as child tokens
  for the composer to interpret.
- Token indexing continues through subsequent tokens. Token copying preserves
  error tokens, and indentation rebasing only changes indentation tokens.

Task 1 separates the composer's continuation policy from validity. Lexer recovery
snapshots can participate in inheritance and include expansion; admission to the
composition cache still requires success. Task 3 adds recovery for bounded
composition failures while preserving the unavailable inheritance boundaries.

There is no identified need for separate error-token indexing, copying, or lexer
recovery machinery in the composer. Verify the existing structural behavior with
focused tests. Supporting lexer recovery content is part of changing composition
result and continuation contracts below; it is not a separate implementation
task. Task 2 supplies parser recovery; task 3 supplies recovery from the composer's
own bounded failures.

## Implementation tasks

Each task is intended for a fresh agent with a compact brief and the completed
dependency work available. The tasks define outcomes and ownership without
prescribing helper classes or recovery algorithms.

### 1. Separate token availability from validity and allow recovery streams through composition

Own [ComposedTemplate](../Composition/ComposedTemplate.cs), the relevant
[TemplateComposer](../Composition/TemplateComposer.cs) continuation checks, and
the result consumers that require adaptation.

Allow a result to carry tokens and errors together. Let existing composition
operations process lexer recovery output by changing the relevant rejection
gates. Audit validity checks in tokenization, inheritance, include expansion,
cache admission, and downstream consumers. Preserve diagnostic propagation and
keep downstream consumers conservative until their recovery support is ready.

Reuse existing indexing, token copying, and indentation handling. Verify their
behavior with recoverable input rather than introducing new machinery without
evidence of a missing guarantee. Recovery from composition's own failures belongs
to task 3.

**Acceptance:** the agreed result states are representable; lexer errors can
coexist with useful composed output; source locations and diagnostic origins
survive; erroneous results cannot enter successful-result composition caches or
reach lowering; warnings retain their existing behavior.

**Dependencies:** none; uses the recovery contracts above.

### 2. Integrate DiagnosticBag and conservative recovery into the parser

Own [Parser](Parser.cs), [TokenCursor](TokenCursor.cs), and construct-specific
parsing and validation in this module.

Accumulate source errors and recover through independent content at trustworthy
boundaries. Handle upstream error markers without redundant diagnostics. Account
for nesting, partially consumed constructs, and parser state such as the document
type. Cancellation and internal programming failures remain distinct from source
diagnostics.

This work can use explicitly constructed recovery streams and does not need to
wait for recovery from the composer's own failures.

**Acceptance:** multiple independent parser errors are collected; known upstream
damage does not routinely cause cascades; parsing terminates and honors
cancellation; valid-input AST behavior remains unchanged; erroneous input cannot
produce a document accepted for lowering.

**Dependencies:** task 1.

**Implemented:** the parser accepts a caller-supplied diagnostic bag and returns a
nullable document. Callers seed composition diagnostics once; runtime compilation
translates a failed parse into `SourceException`, while source generation reports
the combined diagnostics directly. Source failures unwind through a
parser-private exception to structural recovery boundaries. Node parsers own
construct-specific recovery policies and use shared parser synchronization. Owning parser fixtures
cover mixed diagnostic origins using real lexer output and constructed composition
recovery content; task 3 adds actual composition-failure continuation.

### 3. Recover from composition failures

Own recovery behavior in [TemplateComposer](../Composition/TemplateComposer.cs)
and its composition collaborators.

Implement the agreed policies for failed source resolution, cycles, invalid
composition directives and inheritance operations, and unavailable layouts.
Continue independent work when meaningful, preserving the agreed representation
of affected regions and encountered dependencies.

Preserve inheritance-before-include ordering: recovery must not open includes
from discarded bodies. Do not treat a child as a standalone template when its
parent layout is unavailable. Preserve reference-chain, reader-ownership, and
cache guarantees.

**Acceptance:** local composition failures do not automatically discard unrelated
usable content or prevent later independent diagnostics; ambiguous inheritance
stops at the agreed boundary; encountered missing sources remain dependencies;
erroneous composition results are not cached as successful sources or fragments.

**Dependencies:** task 1. Can proceed alongside task 2 with file ownership
coordinated between agents.

**Implemented:** failed includes become damage markers and composition continues
through independent content. Filtered includes discard their headers and arguments
with their paths. Forbidden standalone blocks discard their bounded bodies before
include expansion. Unavailable inheritance remains local to the affected fragment;
an including caller marks its include as damaged. Source spans, encountered
dependencies, and successful-cache admission rules are preserved.

### 4. Integrate runtime compilation and source generation

Own [TemplateCompiler](../../Public/Compilation/TemplateCompiler.cs) and
[TemplateGeneration](../SourceGeneration/TemplateGeneration.cs), including the
surrounding orchestration where necessary.

Both paths must permit diagnostic parsing when recovery content exists, combine
diagnostics without duplication, and enforce the error gate before lowering.
Source generation needs explicit attention because it currently rejects failed
composition before parsing is reached. Preserve dependency tracking and
regeneration behavior for failed inputs.

**Acceptance:** runtime compilation and source generation report combined
diagnostics; neither lowers erroneous content; warning and cancellation behavior
remain correct; dependency changes can invalidate and repair previously failed
source-generation results.

**Dependencies:** tasks 2 and 3.

### 5. Validate the complete feature and finish documentation

Have a fresh agent inspect integrated behavior and identify remaining gaps across
module boundaries. Verify the central acceptance scenario through both runtime
compilation and source generation, along with the agreed recovery limits.

Reconcile module design documents and affected public documentation with the
implemented behavior. Run the normal test and coverage workflow, consolidate
focused parser and composer benchmark results, and assess valid-input overhead
against the baseline.

**Acceptance:** the agreed contracts are demonstrated end to end; remaining
diagnostic blind spots and intentional coverage exclusions are documented;
performance conclusions are supported by measurements.

**Dependencies:** task 4.

## Execution order and handoff requirements

```mermaid
flowchart TD
    composition["1. Availability and continuation"] --> parser["2. Parser diagnostics and recovery"]
    composition --> recovery["3. Composition failure recovery"]
    parser --> integration["4. Runtime and source generation"]
    recovery --> integration
    integration --> validation["5. Integrated validation and documentation"]
```

Each brief must include the task scope, accepted contracts, dependency commits or
exact baseline, relevant paths, exclusions, and existing validation results.
Agents must read the applicable repository instructions. New findings can justify
contract changes, but changes affecting another task must be coordinated rather
than silently assumed.

Every substantive implementation task includes its own tests, documentation,
formatting, and review; task 5 is not a deferred testing phase. Follow `AGENTS.md`,
including fresh-agent test design and implementation, isolated owning-fixture
coverage, and a separate fresh-agent simplicity and performance review without
inherited implementation history. Resolve justified findings and verify resulting
changes before completion.

For performance-sensitive changes, capture a baseline before edits, add or update
focused benchmarks under `Tests/Pug.Perf`, and use `Scripts/Run-PerfTests.ps1` with
the narrowest useful filter. Report timing, allocations, and summary locations.
Use the normal `Scripts/Run-Tests.ps1` workflow where required, and follow the
repository's process monitoring and cleanup rules for all build, test, and
performance runs.
