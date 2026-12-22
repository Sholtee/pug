# Parser

## Module purpose

The parser turns the tokens from [composition](../Composition/README.md) into
a Pug syntax tree. It checks template structure and preserves embedded C# and
source locations for the [AST lowerer](../ASTLowerer/README.md).

## Key types

| Type | Role |
| --- | --- |
| [Parser](Parser.cs) | Recognizes constructs, checks their bodies and determines the document type. |
| [TokenCursor](TokenCursor.cs) | Tracks the current token and its source location. |
| [Node](Nodes.cs) and [Block](Block.cs) | Represent a single construct and an ordered group of constructs. |
| [TextBodyNode](Nodes.cs) | Represents text, a C# expression or an interpolated element. Elements and output statements group these nodes in a block. |
| [ElementNode](Nodes.Element.cs) | Stores the tag name, attributes, self-closing flag and body. Reports content inside HTML void elements. |
| [CodeNode](Nodes.Statements.cs) | Reports `goto` and jumps into the surrounding template at the keyword identified by [CodeAnalysis](../CodeAnalysis/README.md). |
| [CommentNode](Nodes.Statements.cs) | Checks rendered comments against the effective document mode. |
| [FilterNode](Nodes.Filter.cs) | Stores a filter name and its arguments, keeping the text nodes in source order. |
| [Document](Document.cs) | Combines the root block, namespace imports and effective doctype. |