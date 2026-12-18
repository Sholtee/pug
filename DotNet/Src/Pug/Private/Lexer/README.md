# Lexer

## Module purpose

The lexer turns one PUG source into tokens for [composition](../Composition/README.md).
It distinguishes indentation, markup, text and embedded C# while preserving
where each token came from.

## Key types

| Type | Role |
| --- | --- |
| [Lexer](Lexer.cs) | Reads tokens on demand, starting in preamble mode by default. It uses the caller's C# parse options. |
| [LexerMode](LexerMode.cs) | Selects the rules that apply at the current position and the order to try them. |
| [LexerState](LexerState.cs) | Tracks the reader, indentation and diagnostics for one tokenization. |
| [Token](Tokens.cs) | Represents a piece of PUG syntax and its source span. |
| [ErrorToken](Tokens.Error.cs) | Marks a region the lexer had to skip to resume reading. |

## Workflow

```mermaid
flowchart TD
    source["Lexer.Tokenize"] --> rules["Apply the current mode's rules"]
    rules -->|PUG match| token["Emit the token with its source span"]
    rules -->|Embedded code| roslyn["Parse C# with Roslyn and record errors"]
    roslyn -->|Clear boundary| token
    roslyn -->|Unclear boundary| recover["Skip to the next reliable statement boundary"]
    rules -->|Unrecognized input| recover
    recover --> error["Emit an ErrorToken and resume"]
    token --> output["Tokens and diagnostics for composition"]
    error --> output
```
