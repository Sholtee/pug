# Parser Design

The parser converts available `ComposedTemplate` content into a PUG `Document` AST
when no stage has reported errors, and otherwise continues collecting diagnostics.
It groups tokens into typed nodes and nested blocks, retaining embedded C# syntax
and source spans for lowering. It has no source readers or file-resolution work.
It accepts a caller-supplied diagnostic bag containing upstream diagnostics and
appends parser diagnostics without changing the published composition result.
Callers must handle unavailable content before invoking the parser; passing it
violates the parser's input contract and throws an argument exception. Available
content is parsed even when upstream errors exist, so independent parser
diagnostics can still be collected. Callers consume the document and diagnostic
bag according to their own reporting contract. Cancellation is observed while
parsing available content.

See [Lexer/Design.md](../Lexer/Design.md) for tokenization,
[Composition/Design.md](../Composition/Design.md) for input composition, and
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for conversion of the AST into C#.

## Key classes

`Parser.TryParse` reports success and supplies a complete document with read-only
node collections only after parsing with no errors in the supplied bag. Failure
leaves the document output null. Warnings permit success.
Each call owns its parsing state, so independent parses do not share progress
or document settings.

| Class | Purpose |
| --- | --- |
| [Parser](Parser.cs) | Coordinates construct parsing, shared body grammar, and the document's effective doctype. |
| [TokenCursor](TokenCursor.cs) | Provides token navigation, structural position, diagnostic locations, and cancellation support. |
| [Document](Document.cs) | Holds namespace imports in ordinal order, the root block, and the declared or inferred doctype. |
| [Block](Block.cs) | Groups nodes into an ordered body. |
| [Node](Nodes.cs) | Represents a PUG construct with its source location. |
| [DocType](DocType.cs) | Describes the effective document type used by downstream rendering rules. |

## Workflow

```mermaid
flowchart TD
    source["Available composed content and upstream diagnostics"] --> parser["Parser: organize structure and diagnose independent content"]
    cursor["TokenCursor: token access and locations"] --> parser
    nodes["Node families: construct-specific grammar"] --- parser
    parser -->|Complete, no errors| document["Document: nested blocks, imports, and effective doctype"]
    document --> lowerer["AST lowerer: translate template behavior into C#"]
    parser --> errors["Caller diagnostic bag: upstream then parser diagnostics"]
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

Named attributes and attribute spreads carry their source locations and escaping
flags into lowering. Spreads always carry an expression. Named attributes can omit
the expression, as in `input(disabled)`.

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

Structural validation covers element attribute order, duplicate explicit IDs,
required branch bodies, and duplicate case defaults. Element parsing also rejects
meaningful content in statically named void elements outside XML mode, reporting diagnostics
as each element finishes parsing.
This check uses the declared document mode supplied by composition, including a
declaration whose output appears after the element. Dynamic element names are not
evaluated by the parser.
The lexer supplies parsed embedded C#;
the parser preserves it for lowering without taking responsibility for C# type
checking or name resolution.

## Document type and diagnostics

Composition supplies the effective root template's explicit declaration before
parsing starts, so its rendering mode applies to all elements. Consuming that
declaration creates its output node without changing the selected mode. Without
an explicit declaration, an error-free parse infers HTML mode only when the first
root node is an element with the static name `html`; dynamic names do not
participate in inference. The inferred mode does not insert a doctype node into
the output.

Unexpected tokens and missing required tokens add diagnostics while parsing
continues through independent content.
Nodes and embedded C# retain their originating document, including content
inserted by composition. Upstream diagnostics keep their order, severity, origin,
and locations; parser diagnostics follow in discovery order. Node parsers report
construct-specific errors directly, so completed elements remain diagnosed even
when recovery discards an enclosing construct. These errors are collected even
when earlier stages or grammar checks reported errors.
The caller supplies upstream diagnostics exactly once. No partial document is
returned when any stage reports errors.

Recovery continues inside a known body when its owner remains trustworthy.
Otherwise the affected construct and its dependent branches are abandoned;
enclosing block boundaries remain the owning construct's responsibility. Case
sections retain their case grammar during recovery. Already-diagnosed opaque
damage produces no new diagnostic merely by being encountered. A damaged body
does not count as an absent required body. Bounded expression errors retain their
ordinary tokens and remain available for structural parsing.

Node parsers own construct-specific recovery boundaries and dependent-branch
rules. The parser supplies shared synchronization, preserving enclosing boundaries
and handling the recovery signal. The enclosing grammar supplies recovery rules
for opaque damage whose original construct is unknown.
Recovery makes progress or returns to an enclosing boundary. Cancellation remains
active throughout, and internal invariant failures propagate. Rejected doctypes
do not change document state.
