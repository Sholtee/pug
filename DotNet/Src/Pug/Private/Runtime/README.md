# Runtime helpers

## Module purpose

Runtime helpers turn model values and template content into UTF-8 markup.
Both [runtime-compiled](../Compilation/README.md) and
[source-generated](../SourceGeneration/README.md) renderers call them
from the [generated method](../ASTLowerer/GeneratedCode.md).

## Key types

| Type | Role |
| --- | --- |
| [`RenderRequest<TModel>`](../../Public/RenderRequest.cs) | Supplies the model, output stream and cancellation token for a render. |
| [HtmlWriter](HtmlWriter.cs) | Writes markup to the caller's stream. |
| [HtmlWriterExtensions](HtmlWriterExtensions.cs) | Escapes content and combines explicit attributes with attribute spreads. |
| [AttributeItem](AttributeItem.cs) | Represents one attribute or spread evaluated by the renderer. |
| [FilterHelpers](FilterHelpers.cs) | Passes content, arguments and the cancellation token to a registered filter. |
| [EachSource](EachSource.cs) | Preserves declared loop variable types when the collection is dynamic. |
| [IEnumerableExtensions](IEnumerableExtensions.cs) | Supplies values, keys or indexes for `each` loops. |
| [MixinBlock](MixinBlock.cs) | Lets a mixin render optional content from its caller. |
| [JsonObject](JsonObject.cs) | Holds the read-only object data behind [JsonModel](../../Public/JsonModel.cs). |