# Lexer Design

The lexer recognizes PUG syntax and supplies typed tokens to composition. It
distinguishes markup, structural indentation, text, and embedded C# according to
the current grammar context. Tokens preserve their source locations for later
diagnostics.

See [Composition/Design.md](../Composition/Design.md) for eager source composition
and [Parser/Design.md](../Parser/Design.md) for the downstream AST. Composition
enumerates the lexer before handing a complete token stream to the parser.

## Key types

| Type | Purpose |
| --- | --- |
| [Lexer](Lexer.cs) | Reuses C# parsing configuration while coordinating token recognition under the selected grammar modes. |
| [IStringBuilderPool / StringBuilderPool](StringBuilderPool.cs) | Defines temporary buffer ownership and reuses buffers across tokenizations, growing with demand without blocking borrowers. |
| [LexerMode](LexerMode.cs) | Defines valid tokens, precedence, and transitions for a grammar context. |
| [LexerState](LexerState.cs) | Carries the source, indentation context, C# parsing options, and diagnostic collection for one tokenization operation. |
| [TokenizationResult](TokenizationResult.cs) | Distinguishes a rule mismatch, an accepted match, and a reported error requiring recovery. |
| [DiagnosticBag](../DiagnosticBag.cs) | Receives source diagnostics through the caller-supplied collection shared with lexer rules. |
| [SourceReader](SourceReader.cs) | Provides source access with lookahead and location tracking. |
| [IndentationContext](IndentationContext.cs) / [LineIndentation](LineIndentation.cs) | Describe and validate structural indentation. |
| [Token](Tokens.cs) | Represents recognized syntax with its source span, error status, and canonical PUG form. |
| [ErrorToken](Tokens.Error.cs) | Represents an opaque damaged region and owns recovery to a trustworthy statement boundary. |
| [CSharpSyntax](CSharpSyntax.cs) / [SourceSpan](SourceSpan.cs) | Associate embedded Roslyn syntax and token ranges with their original source. |
| [TokenWriter](TokenWriter.cs) | Produces canonical PUG text from tokens. |

Grammar modes are shared and immutable during tokenization. Each operation owns
its working state. Readers remain caller-owned; tokenization does not dispose them.

Each lexer owns its buffer pool. Template composition owns a configured lexer,
reused for a runtime compiler's lifetime or across a source generation batch.
Concurrent enumerations require separate readers and diagnostic bags. Each
enumeration owns its token list, indentation state, and current mode.

Tokenizers access the pool through `LexerState` and its `IStringBuilderPool` contract,
borrowing buffers only when aggregation or escape processing needs them.
Each borrower owns its buffer exclusively and returns it before tokens are yielded,
including on failure. Nested tokenization may borrow additional buffers. The pool
retains returned buffers without count or capacity limits for its owner's lifetime;
temporary demand can therefore increase retained memory until the owner becomes
unreachable. Token strings remain independent of returned buffers.

## Workflow

```mermaid
flowchart TD
    source["SourceReader: text and locations"] --> lexer["Lexer: recognize PUG syntax"]
    modes["LexerMode: grammar contexts and precedence"] --> lexer
    state["LexerState: per-operation context"] --- lexer
    lexer --> tokens["Tokens and embedded C# with source spans"]
    tokens --> composition["Composition: resolve template relationships"]
    tokens --> writer["TokenWriter: canonical PUG"]
    lexer --> errors["DiagnosticBag: source diagnostics"]
```

Tokenization is lazy; source errors are reported during enumeration, and recovery
allows subsequent statements in the same source to be examined. Recovery consumes
only the damaged region before yielding its error token; following statements
remain lazy. Cancellation still throws `OperationCanceledException` during enumeration.
The default starting context is `Preamble`; callers may select another initial mode.

## Modes and rule registration

Modes define where syntax is valid and which contexts may follow it. Rule order
establishes precedence when more than one rule could recognize the input. See
[LexerMode.Modes.cs](LexerMode.Modes.cs) for the grammar definitions.

| Mode or mode group | Responsibility |
| --- | --- |
| `Preamble` | Accepts namespace imports, silent comments, and blank lines before ordinary content; a doctype moves to line-end handling. |
| `Statement` | Recognizes ordinary statements, composition directives, branch tokens, and structural layout. |
| `Tag` / `Attributes` | Reads tag shorthand, attributes and spreads, self-closing markers, and transitions into element content. |
| `Text` / `TagInterpolation` | Reads inline text, C# interpolation, and embedded elements; closing an interpolated tag returns to its enclosing text mode. |
| `PipelessText` | Enters an indented text body and handles its text and interpolations. |
| `Filter` / `FilteredInclude` | Reads optional filter arguments, then pipeless content or an include path. |
| `LineEnd` / block-expansion modes | Restricts valid line endings and the ordinary statement subset permitted after `:`. |

New syntax needs both a recognition rule and a place in the grammar's contexts
and transitions. Recognizing a token does not make it valid in every mode.

### Rule result contract

Single-token and composite rules share the `TokenizationResult` contract with
`LexerMode` and `Lexer`. It separates ordinary grammar alternatives from malformed
syntax, so a reported error cannot fall through to another rule.

| Result | Contract |
| --- | --- |
| `NoMatch` | The rule leaves input and token output unchanged and reports no error. Other rules remain eligible. |
| `Matched` | The rule's output and registered next mode are trustworthy, even when the recognized source contains errors. |
| `Error` | The rule or one of its helpers has reported an error requiring recovery. No other rule is tried. |

Only `Matched` rule output is accepted, including for composite rules. A failing
rule may have consumed input. If the entire mode returns `NoMatch`, the lexer
reports the expected token names. Both failures produce an `ErrorToken` before
tokenization resumes in `Statement` mode.

## Recovery and diagnostics

`DiagnosticBag` is the complete diagnostic collection for the lexer run. Tokens
carry source spans but do not own diagnostics or error flags.

A recognized token with a trustworthy boundary retains its type and normal mode
transition even when its source contains an error. Existing diagnostics do not
affect recognition of later valid tokens.

`ErrorToken` represents input whose interpretation or boundary cannot be trusted.
It preserves one source span covering the damaged remainder and its nested
content. The diagnostics that triggered recovery remain in `DiagnosticBag`.
That content is opaque: recovery does not guess its grammar mode or report
separate errors for its descendants.
Skipped regions have no canonical PUG representation. `TokenWriter` emits an
`__ERROR__` marker for each error token so malformed regions remain visible.

Recovery resumes at a sibling or ancestor with an established indentation level
and consistent indentation characters. Blank lines, deeper content, and continued
lines remain part of the damaged region. The boundary belongs to the existing
layout rules, which preserve indentation balance; end-of-source handling closes
remaining levels. Recovery must make progress toward a boundary or end of source and honor
cancellation. `SourceReader` retains its existing source-access contract.

## Indentation and text

Structural indentation defines nesting without requiring a fixed number of
spaces per level. It must use one consistent whitespace character, and an outdent
must return to an established level. Whitespace on blank lines does not establish
a structural indentation style.

Outdent validation precedes changes to input or indentation state, so a rejected
outdent leaves recovery with a trustworthy structural context.

An outdent may close several levels, and end of source closes any remaining
nesting. A caller-supplied indentation offset changes structural indentation
without changing source locations.

Text modes distinguish inline, pipeless, and interpolated-tag content, preserving
text whitespace after the transition into the mode. Tag interpolation uses a
restricted element grammar, with its own continuation back into inline or
pipeless text.

## Embedded C# and diagnostics

The lexer uses Roslyn to recognize embedded C# expressions, statements, and
signatures and report syntax errors. C# type checking and name resolution belong
to later compilation. Each tokenizer reports all Roslyn errors belonging to its
fragment with their original identifiers, localized messages, severity, and
template locations. It owns fragment boundaries and coordinate adjustments;
the shared diagnostic conversion preserves Roslyn metadata. PUG-specific
grammar and restrictions retain PUG diagnostics.

C# warning reporting belongs to compilation, including the consuming compiler
for source-generated templates. Reporting the same warnings during lexing would
duplicate compiler diagnostics. The lexer preserves warning-bearing syntax and
directives when extracting embedded code so compilation can report them, but does
not publish C# warnings itself.
Templates rejected before compilation therefore have no C# warnings.

Tokens and embedded C# retain their originating document and source spans.
Embedded C# spans exclude surrounding PUG delimiters, allowing composition and
parsing to preserve accurate locations for the lowerer's
[source mappings](../ASTLowerer/Design.md#source-mapping).

Keyword conditions and `case` expressions can retain malformed Roslyn syntax
when bounded by the logical line. An `each` statement can retain an erroneous
iterable when its declaration and `in` boundary are valid; malformed declarations
remain strict.

Namespace imports retain their `UsingToken` and remain in `Preamble` mode when
the namespace is malformed or missing. Their line boundary remains trustworthy,
so diagnostics on one import do not prevent recognition of subsequent imports.

Interpolation, dynamic tags, and attribute spreads retain malformed expressions
only when their required closing delimiter remains reliable. Ordinary attribute
values retain strict recognition. An unclear endpoint requires recovery rather
than guessing the following grammar context.

Malformed PUG, invalid indentation, and embedded C# syntax errors are reported to
the caller-supplied `DiagnosticBag` through `LexerState.Diagnostics`, with the
relevant source location. Existing diagnostics do not affect rule recognition;
the rule result determines whether tokenization continues.

The accumulated diagnostics cover the source being enumerated, rather than all
sources in an include or inheritance graph. Consumers must check the diagnostic
collection before using the recovered stream in later stages. Composition fully
enumerates each source and rejects token streams containing lexer errors before
passing tokens to the parser.

The lexer recognizes include and inheritance directives; resolving their sources
belongs to composition.
