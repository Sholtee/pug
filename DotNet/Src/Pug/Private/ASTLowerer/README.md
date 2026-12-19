# AST lowerer

## Module purpose

The lowerer turns the [parser's](../Parser/README.md) abstract syntax tree
(AST) into a [C# render method](GeneratedCode.md). [Runtime compilation](../Compilation/README.md)
and [source generation](../SourceGeneration/README.md) share the same rules.

## Key types

| Type | Role |
| --- | --- |
| [DocumentLowerer](Lowerers.Document.cs) | Builds the render method. Reads use the declaring type to avoid hidden members. Inferred locals preserve `dynamic` in arrays and generic arguments. |
| [LoweringRequest](LoweringRequest.cs) | Supplies C# options and the most-derived public readable instance property for each name. |
| [LoweringRuleSet](LoweringRuleSet.cs) | Selects the rule that translates each kind of node. |
| [LoweringContext](LoweringContext.cs) | Tracks generated names and coordinates nested nodes for one document. |
| [SourceMappingExtensions](SourceMappingExtensions.cs) | Restores compiler warnings for [embedded C#](GeneratedCode.md#source-mapping) and maps diagnostics back to the original template, include or layout. |
| [DependencyCollector](../Compilation/DependencyCollector.cs) | Records the references needed for one runtime compilation. |