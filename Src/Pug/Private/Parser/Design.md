# Parser Design

The parser converts a valid `ComposedTemplate` into a PUG `Document` AST.
It groups tokens into typed nodes and nested blocks, retaining embedded C# syntax
and source spans for lowering. It has no source readers or file-resolution work.
Its entry point rejects composition errors before consuming tokens, even when
recovery content is available, converting the collected diagnostics into
`SourceException`.

See [Lexer/Design.md](../Lexer/Design.md) for tokenization,
[Composition/Design.md](../Composition/Design.md) for input composition, and
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for conversion of the AST into C#.

## Key classes

`Parser.Parse` produces a complete document with read-only node collections.
Each call owns its parsing state, so independent parses do not share progress
or document settings.

| Class | Purpose |
| --- | --- |
| [Parser](Parser.cs) | Coordinates construct parsing, shared body grammar, and the document's effective doctype. |
| [TokenCursor](TokenCursor.cs) | Provides token navigation, diagnostic locations, and cancellation support. |
| [Document](Document.cs) | Holds namespace imports in ordinal order, the root block, and the declared or inferred doctype. |
| [Block](Block.cs) | Groups nodes into an ordered body. |
| [Node](Nodes.cs) | Represents a PUG construct with its source location. |
| [DocType](DocType.cs) | Describes the effective document type used by downstream rendering rules. |

## Workflow

```mermaid
flowchart TD
    source["ComposedTemplate: content and composition metadata"] --> parser["Parser: reject composition errors and organize template structure"]
    cursor["TokenCursor: token access and locations"] --> parser
    nodes["Node families: construct-specific grammar"] --- parser
    parser --> document["Document: nested blocks, imports, and effective doctype"]
    document --> lowerer["AST lowerer: translate template behavior into C#"]
    parser --> errors["Source diagnostics"]
```

The parser owns grammar shared across constructs, including nested bodies and
text sequences. Node parsers own construct-specific grammar and validation.
Adding a construct requires agreement between lexer recognition, parser grammar,
and downstream lowering.

## Node families

| Nodes | Responsibility |
| --- | --- |
| [ElementNode](Nodes.Element.cs) | Element markup, attributes, and child content. Class or ID shorthand without a tag implies `div`. |
| [OutputNode / TextNode](Nodes.Output.cs) | Ordered text, expressions, and interpolated elements with their escaping behavior. |
| [ConditionalNode](Nodes.Conditional.cs) | A complete conditional chain, including an optional final `else`. |
| [EachNode](Nodes.Each.cs) | Iteration with an optional empty-source branch. |
| [CaseNode](Nodes.Case.cs) | Ordered case sections, preserving the distinction between a missing body and an empty body. |
| [MixinDeclarationNode / MixinCallNode](Nodes.Mixin.cs) | Reusable content declarations and calls with arguments and caller content. |
| [FilterNode](Nodes.Filter.cs) | Named filtering of content with arguments. |
| [Statement nodes](Nodes.Statements.cs) | Doctypes, rendered or silent comments, unbuffered C#, while loops, and mixin caller-block output. |

Includes, inheritance operations, and namespace directives are handled during
composition. They do not become parser nodes; collected namespace imports enter
the `Document` separately from its body.

## Bodies and text

- **Structural blocks.** Indentation defines nested bodies, with nodes retaining
  their source order. Structural blank lines do not contribute body content.
- **Block expansion.** A body may be an indented block or a single node introduced
  by `:`. Constructs distinguish optional bodies from required bodies.
- **Text sequences.** Inline, pipeless, and interpolated-tag content preserve
  text and expression order under their respective grammar rules.
- **Element bodies.** Inline text, rendered expressions, and pipeless text supply
  the complete element body. An additional indented body is not accepted after
  inline content. Self-closing elements have no child body.
- **Tag interpolation.** Interpolated elements use a restricted grammar: `:` can
  nest another element, and `]` closes the interpolation. They do not enter the
  general statement grammar.

Structural validation covers duplicate explicit element IDs, required branch
bodies, and duplicate case defaults. The lexer supplies parsed embedded C#;
the parser preserves it for lowering without taking responsibility for C# type
checking or name resolution.

## Document type and diagnostics

A declared doctype sets the document's rendering mode. Without one, the parser
infers HTML mode only when the first root node is an element with the static name
`html`; dynamic names do not participate in inference. The inferred mode does not
insert a doctype node into the output.

Unexpected tokens and missing required tokens produce `SourceException`
diagnostics at the relevant source location. Nodes and embedded C# retain their
originating document through parsing, including content inserted by composition.
Parsing supports cancellation and stops on the first error; no partial AST is
returned as a successful result.
Composition diagnostics retain their order, severity, origin, and source locations
at the parser boundary. Failed composition does not produce additional parser
errors, and cancellation takes precedence over reporting composition errors.
