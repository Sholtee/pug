# AST lowerer

## Module purpose

The lowerer turns the [parser's](../Parser/README.md) abstract syntax tree
(AST) into a [C# render method](GeneratedCode.md). [Runtime compilation](../Compilation/README.md)
and [source generation](../SourceGeneration/README.md) share the same rules.
If lowering fails, the caller receives diagnostics and no compilation unit.

## Key types

| Type | Role |
| --- | --- |
| [DocumentLowerer](Lowerers.Document.cs) | Builds the render method for a template. |
| [LoweringRequest](LoweringRequest.cs) | Supplies the model type and code generation options. |
| [DataProperty](DataProperty.cs) | Describes a model property in the [template data scope](GeneratedCode.md#data-scope). |
| [LoweringRuleSet](LoweringRuleSet.cs) | Selects the rule that translates each kind of node. |
| [LoweringContext](LoweringContext.cs) | Tracks generated names and diagnostics for one document. |
| [SourceMappingExtensions](SourceMappingExtensions.cs) | Maps diagnostics from [embedded C#](GeneratedCode.md#source-mapping) to Pug source locations. |
| [DependencyCollector](../Compilation/DependencyCollector.cs) | Records the references needed for one runtime compilation. |
