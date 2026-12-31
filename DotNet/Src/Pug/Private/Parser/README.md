# Parser

## Module purpose

The parser turns the tokens from [composition](../Composition/README.md) into
a Pug syntax tree. It checks template structure and preserves
[C# syntax](../CodeAnalysis/README.md) and source locations for the
[AST lowerer](../ASTLowerer/README.md).

## Key types

| Type | Role |
| --- | --- |
| [Parser](Parser.cs) | Builds a document from composed tokens. |
| [BlockExpansionNormalizer](BlockExpansionNormalizer.cs) | Streams colon expansions as indented blocks within statements and tag interpolations. |
| [TokenCursor](TokenCursor.cs) | Tracks the parser's position and depth in the normalized token stream. |
| [Document](Document.cs) | Combines the root block, namespace imports and effective doctype. Infers the output extension from the doctype and root element. |
| [IParserCompletion](IParserCompletion.cs) | Lets node parsers validate the assembled document. |
| [Node](Nodes.cs) | Represents a Pug construct and its source span. |
| [Block](Block.cs) | Groups nodes in document order. |
| [TextBodyNode](Nodes.cs) | Represents literal text, a C# expression or an interpolated element. |
| [DoctypeNode](Nodes.Statements.cs) | Represents an explicit `doctype` declaration. |
| [DocType](DocType.cs) | Describes the declared or inferred doctype and its rendering mode. |
| [ElementNode](Nodes.Element.cs) | Represents a tag with its attributes and content. |
| [ConditionalNode](Nodes.Conditional.cs) | Parses an `if` or `unless` and its alternatives. |
| [EachNode](Nodes.Each.cs) | Parses an `each` loop and its optional `else` body. |
| [CodeNode](Nodes.Statements.cs) | Represents unbuffered C# statements. |
| [MixinNode](Nodes.Mixin.cs) | Groups the nodes that share mixin parsing state. |
| [MixinDeclarationNode](Nodes.Mixin.cs) | Defines a mixin's parameters and body. |
| [MixinCallNode](Nodes.Mixin.cs) | Invokes a mixin with optional arguments and caller content. |
| [MixinBlockNode](Nodes.Mixin.cs) | Marks where a mixin inserts content supplied by its caller. |
| [CommentNode](Nodes.Statements.cs) | Represents a rendered or silent comment. |
| [FilterNode](Nodes.Filter.cs) | Represents a filter invocation with its arguments and input. |
