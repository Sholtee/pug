# Parser Design

The parser converts a complete `ComposedTemplate` into a PUG `Document` AST.
It groups tokens into typed nodes and nested blocks, retaining embedded C# syntax
and source spans for lowering. It has no source readers or file-resolution work.

See [Lexer/Design.md](../Lexer/Design.md) for tokenization,
[Composition/Design.md](../Composition/Design.md) for input composition, and
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for conversion of the AST into C#.

## Key classes

Each `Parser.Parse` call creates a fresh parser and cursor. Mutable parsing state
stays within that operation; the result uses records and read-only collections
to describe the document, blocks, and nodes.

| Class | Purpose |
| --- | --- |
| [Parser](Parser.cs) | Dispatches statement tokens, parses shared body and text structures, and tracks the effective doctype. |
| [TokenCursor](TokenCursor.cs) | Advances through the composed token list, retains the previous token for diagnostics, and checks cancellation. |
| [Document](Document.cs) | Holds namespace imports in ordinal order, the root block, and the declared or inferred doctype. |
| [Block](Block.cs) | Represents an ordered node sequence; `Block.Empty` represents an empty body. |
| [Node](Nodes.cs) | Base record carrying a node's source span. Concrete records and their parsing methods live in `Nodes.*.cs`. |
| [DocType](DocType.cs) | Describes the effective document type used by downstream rendering rules. |

## Workflow

```mermaid
flowchart TD
    source["ComposedTemplate: tokens and imports"] --> parser["Create Parser and TokenCursor"]
    parser --> block["Parse root block; skip structural newlines"]
    block --> dispatch["Consume a statement token and dispatch by token type"]
    dispatch --> node["Node.Parse: read construct-specific tokens"]
    node -->|Nested body| nested["Shared block or text parsing"]
    nested -->|Statements| dispatch
    node --> ast["Collect typed nodes in source order"]
    ast --> validateEnd["Require EosToken and reject trailing tokens"]
    validateEnd --> document["Create Document with imports and effective doctype"]
```

`ParseNode` consumes the introducing token before calling the concrete node's
`Parse` method. Node parsers own construct-specific syntax; shared parser methods
own cursor operations, nested bodies, text sequences, and expected-token errors.
Dispatch is an explicit switch, so a new statement kind needs a matching case.

## Node families

| Nodes | Representation |
| --- | --- |
| [ElementNode](Nodes.Element.cs) | Static or dynamic tag name, ordered attributes and spreads, self-closing flag, and child block. Class or ID shorthand without a tag becomes a `div`. |
| [OutputNode / TextNode](Nodes.Output.cs) | Ordered output containing literal text, expressions, and interpolated elements; text expressions retain their escaping flag. |
| [ConditionalNode](Nodes.Conditional.cs) | One complete conditional chain with ordered branches, including negation and the optional final `else`. |
| [EachNode](Nodes.Each.cs) | Iteration declarations, source expression, body, and optional empty-source `else` body. |
| [CaseNode](Nodes.Case.cs) | Ordered `when` and `default` sections; a missing section body remains distinct from an empty block. |
| [MixinDeclarationNode / MixinCallNode](Nodes.Mixin.cs) | Mixin signatures or arguments and bodies, retaining source spans for default and argument expressions. |
| [FilterNode](Nodes.Filter.cs) | Filter name, arguments, and content block. |
| [Statement nodes](Nodes.Statements.cs) | Doctypes, rendered or silent comments, unbuffered C#, while loops, and mixin caller-block output. |

Includes, inheritance operations, and namespace directives are handled during
composition. They do not become parser nodes; collected namespace imports enter
the `Document` separately from its body.

## Bodies and text

- **Structural blocks.** `ParseBlock` skips structural newlines and reads nodes
  until an outdent or end of source. Indented-body parsing consumes the matching
  indent and outdent tokens.
- **Block expansion.** Shared body parsing first tries `:` followed by one node,
  then an indented block. Optional bodies use `Block.Empty` when absent; required
  bodies report a missing indentation token.
- **Text sequences.** `ParseTextBody` accepts the tokens for its inline, pipeless,
  or interpolated-tag mode, preserving text and expression order. It stops before
  tokens belonging to the surrounding grammar.
- **Element bodies.** Inline text, rendered expressions, and pipeless text supply
  the complete element body. An additional indented body is not accepted after
  inline content. Self-closing elements have no child body.
- **Tag interpolation.** Interpolated elements use a restricted grammar: `:` can
  nest another element, and `]` closes the interpolation. They do not enter the
  general statement grammar.

Node parsers validate their own structure, such as duplicate explicit element
IDs, required branch bodies, and duplicate case defaults. They reuse Roslyn
syntax already produced by the lexer rather than parsing embedded C# again.

## Document type and diagnostics

A declared doctype sets the document's rendering mode. Without one, the parser
infers HTML mode only when the first root node is an element with the static name
`html`; dynamic names do not participate in inference. The inferred mode does not
insert a doctype node into the output.

Unexpected tokens and missing required tokens produce `SourceException`
diagnostics. Expected-token errors use the current token's start, or the previous
token's end when the stream has run out, with the owning construct as a fallback.
Node spans and embedded C# spans retain the originating document through parsing,
including content inserted by composition. Cancellation is checked as the cursor
advances. Parsing stops on the first error rather than returning a partial AST.
