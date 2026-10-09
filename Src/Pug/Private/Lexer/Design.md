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
| [Lexer](Lexer.cs) | Coordinates token recognition under the selected grammar modes. |
| [LexerMode](LexerMode.cs) | Defines valid tokens, precedence, and transitions for a grammar context. |
| [LexerState](LexerState.cs) | Carries the source, indentation context, C# parsing options, and diagnostic collection for one tokenization operation. |
| [TokenizationResult](TokenizationResult.cs) | Distinguishes a rule mismatch, an accepted match, and a reported error that stops tokenization. |
| [DiagnosticBag](../DiagnosticBag.cs) | Receives source diagnostics through the caller-supplied collection shared with lexer rules. |
| [SourceReader](SourceReader.cs) | Provides source access with lookahead and location tracking. |
| [IndentationContext](IndentationContext.cs) / [LineIndentation](LineIndentation.cs) | Describe and validate structural indentation. |
| [Token](Tokens.cs) | Represents recognized syntax with its source span and canonical PUG form. |
| [CSharpSyntax](CSharpSyntax.cs) / [SourceSpan](SourceSpan.cs) | Associate embedded Roslyn syntax and token ranges with their original source. |
| [TokenWriter](TokenWriter.cs) | Produces canonical PUG text from tokens. |

Grammar modes are shared and immutable during tokenization. Each operation owns
its working state. Readers remain caller-owned; tokenization does not dispose them.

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

Tokenization is lazy; source errors are reported during enumeration and stop the
sequence. Cancellation still throws `OperationCanceledException` during enumeration.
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
| `Matched` | The rule's output is accepted and its registered next mode applies. |
| `Error` | The rule or one of its helpers has reported an error. No other rule is tried, and tokenization stops. |

Only `Matched` output is yielded, including for composite rules. A failing rule
may have consumed input, but its output is not accepted and no recovery is attempted.
If the entire mode returns `NoMatch`, the lexer reports the expected token names
and stops.

## Indentation and text

Structural indentation defines nesting without requiring a fixed number of
spaces per level. It must use one consistent whitespace character, and an outdent
must return to an established level. Whitespace on blank lines does not establish
a structural indentation style.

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
to later compilation.

Tokens and embedded C# retain their originating document and source spans.
Embedded C# spans exclude surrounding PUG delimiters, allowing composition and
parsing to preserve accurate locations for the lowerer's
[source mappings](../ASTLowerer/Design.md#source-mapping).

Malformed PUG, invalid indentation, and embedded C# syntax errors are reported to
the caller-supplied `DiagnosticBag` through `LexerState.Diagnostics`, with the
relevant source location. Existing diagnostics do not affect rule recognition;
the rule result determines whether tokenization continues.

An error can leave the consumer with tokens yielded before the failure.
Consumers must check the diagnostic collection before treating the enumerated
sequence as a complete token stream suitable for later stages.

The lexer recognizes include and inheritance directives; resolving their sources
belongs to composition.
