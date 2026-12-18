# Parser

## Module purpose

The parser turns the tokens from [composition](../Composition/README.md) into
a PUG syntax tree. It checks template structure and preserves embedded C# and
source locations for the [AST lowerer](../ASTLowerer/README.md).

## Key types

| Type | Role |
| --- | --- |
| [Parser](Parser.cs) | Recognizes constructs, checks their bodies and determines the document type. |
| [TokenCursor](TokenCursor.cs) | Tracks the current token and its source location. |
| [Node](Nodes.cs) and [Block](Block.cs) | Represent a single construct and an ordered group of constructs. |
| [TextBodyNode](Nodes.cs) | Represents text, a C# expression or an interpolated element. Elements and output statements group these nodes in a block. |
| [FilterNode](Nodes.Filter.cs) | Stores a filter name and its arguments, keeping the text nodes in source order. |
| [Document](Document.cs) | Combines the root block, namespace imports and effective doctype. |