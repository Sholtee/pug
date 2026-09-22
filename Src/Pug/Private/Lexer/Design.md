# Lexer Design

The lexer turns PUG source text into a lazy sequence of typed tokens. Explicit
lexer modes select which token rules are valid at each position; tokens carry
source spans and, where needed, parsed Roslyn syntax for embedded C#.

See [Composition/Design.md](../Composition/Design.md) for eager source composition
and [Parser/Design.md](../Parser/Design.md) for the downstream AST. Composition
enumerates the lexer before handing a complete token stream to the parser.

## Key classes

The built-in mode graph is constructed once and frozen for reuse. Each tokenization
enumeration creates its own mutable `LexerState`, indentation stack, and token
buffer. Source readers belong to the caller; tokenization does not dispose them.

| Class | Purpose |
| --- | --- |
| [Lexer](Lexer.cs) | Runs the current mode, yields emitted tokens, and follows the selected continuation until end of source. |
| [LexerMode](LexerMode.cs) | Stores ordered token rules, their continuation modes, and expected token names for diagnostics. |
| [LexerState](LexerState.cs) | Holds the source reader, indentation offset, and indentation state for one run. |
| [SourceReader](SourceReader.cs) | Provides buffered lookahead and consumption while tracking the source document and location. |
| [IndentationContext](IndentationContext.cs) / [LineIndentation](LineIndentation.cs) | Track active indentation levels and inspect line breaks and indentation prefixes. |
| [Token](Tokens.cs) | Base record for a token's source span and canonical PUG serialization. Concrete rules live in `Tokens.*.cs`. |
| [CSharpSyntax](CSharpSyntax.cs) / [SourceSpan](SourceSpan.cs) | Associate embedded Roslyn syntax and token ranges with their original source. |
| [TokenWriter](TokenWriter.cs) | Serializes tokens as canonical PUG, including structural indentation and pipeless text. |

## Workflow

```mermaid
flowchart TD
    source["SourceReader"] --> state["Create LexerState and start in Preamble mode"]
    state --> mode["Try current mode's registrations in order"]
    mode --> match["First successful rule consumes input and emits tokens"]
    match --> output["Yield tokens"]
    output --> isComplete{"Last token is EosToken?"}
    isComplete -->|No| next["Select the rule's continuation mode"]
    next --> mode
    isComplete -->|Yes| done["Finish enumeration"]
    mode -->|No matching rule| error["SourceException at the current location"]
```

Callers can also select an explicit initial mode. Cancellation is checked on
each loop iteration; lexing failures and cancellation surface during enumeration.

## Modes and rule registration

[LexerMode.Modes.cs](LexerMode.Modes.cs) defines the grammar transitions. Modes
reuse registrations through `Include`, which preserves each included rule's
continuation. Registration order matters: the first successful rule wins.

| Mode or mode group | Responsibility |
| --- | --- |
| `Preamble` | Accepts namespace imports, silent comments, and blank lines before ordinary content; a doctype moves to line-end handling. |
| `Statement` | Recognizes ordinary statements, composition directives, branch tokens, and structural layout. |
| `Tag` / `Attributes` | Reads tag shorthand, attributes and spreads, self-closing markers, and transitions into element content. |
| `Text` / `TagInterpolation` | Reads inline text, C# interpolation, and embedded elements; closing an interpolated tag returns to its enclosing text mode. |
| `PipelessText` | Enters an indented text body and handles its text and interpolations. |
| `Filter` / `FilteredInclude` | Reads optional filter arguments, then pipeless content or an include path. |
| `LineEnd` / block-expansion modes | Restricts valid line endings and the ordinary statement subset permitted after `:`. |

`Register` adapts a rule that emits one token. `RegisterComposite` supports rules
that emit a sequence, such as several outdents followed by end of source.
`Freeze` recursively freezes the reachable mode graph, including cycles.
New syntax needs a token rule and registrations in the appropriate modes;
token recognition alone does not make it valid in every context.

## Indentation and text

[LayoutToken](Tokens.LayoutToken.cs) reads a line prefix once, then selects a
newline, indent, or outdent. Indentation uses a stack of observed widths rather
than a fixed number of spaces. Structural indentation must use one consistent
whitespace character, and an outdent must return to a recorded level. Whitespace
on blank lines does not establish a structural indentation style.

An outdent can close several levels. [EosToken](Tokens.Eos.cs) closes all remaining
levels before emitting the final token. The caller's indentation offset adjusts
structural token widths for composition without changing their source locations.

Text modes distinguish inline, pipeless, and interpolated-tag content, preserving
text whitespace after the transition into the mode. Tag interpolation uses a
restricted element grammar, with its own continuation back into inline or
pipeless text.

## Embedded C# and diagnostics

Token rules parse embedded expressions, statements, and signatures with Roslyn.
For example, [ExpressionToken](Tokens.ExpressionToken.cs) reads an expression and
reports invalid syntax at the corresponding source offset. C# type checking and
name resolution happen later in compilation.

Every token has a `SourceSpan`. Embedded `CSharpSyntax<TSyntax>` values retain
their own spans, excluding surrounding PUG delimiters, so composition and parsing
can preserve them for the lowerer's
[source mappings](../ASTLowerer/Design.md#source-mapping).

When no registration matches, the lexer reports the current mode's expected
token names in a `SourceException`. Individual rules also report malformed
expressions, invalid indentation, and other lexical errors at their source
locations. The lexer recognizes include and inheritance directives; resolving
their sources belongs to composition.
