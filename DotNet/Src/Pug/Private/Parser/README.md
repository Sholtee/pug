# Parser

## Module purpose

The parser turns the tokens from [composition](../Composition/README.md) into
a Pug syntax tree. It checks template structure and preserves embedded C# and
source locations for the [AST lowerer](../ASTLowerer/README.md).

## Key types

| Type | Role |
| --- | --- |
| [Parser](Parser.cs) | Dispatches tokens, parses blocks, manages recovery and shares typed state between node parsers for a single parse. |
| [TokenCursor](TokenCursor.cs) | Tracks the current token and its source location. |
| [Node](Nodes.cs) and [Block](Block.cs) | Represent a single construct and an ordered group of constructs. |
| [TextBodyNode](Nodes.cs) | Parses text, C# expressions and interpolated elements in inline, pipeless and interpolated tag bodies. |
| [DoctypeNode](Nodes.Statements.cs) and [DocType](DocType.cs) | Accept the declaration selected by composition or infer HTML mode from the first content node after leading mixin declarations. |
| [ElementNode](Nodes.Element.cs) | Stores the tag name, attributes, self-closing flag and body. Reports content inside HTML void elements. |
| [CodeNode](Nodes.Statements.cs) | Reports `goto` and jumps into the surrounding template at the keyword identified by [CodeAnalysis](../CodeAnalysis/README.md). |
| [MixinDeclarationNode](Nodes.Mixin.cs) and [MixinBlockNode](Nodes.Statements.cs) | Track declaration scope so a bare `block` can only refer to a caller's content inside a mixin declaration. |
| [CommentNode](Nodes.Statements.cs) | Checks rendered comments in source order once the document mode is known. |
| [FilterNode](Nodes.Filter.cs) | Stores a filter name and its arguments, keeping the text nodes in source order. |
| [Document](Document.cs) | Combines the root block, namespace imports and effective doctype. |
