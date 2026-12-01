# Runtime Design

The runtime layer implements the writing and execution helpers called by generated
render methods, alongside read-only JSON model data. Runtime-compiled and
source-generated templates use the same helpers. Helpers called by generated
code have public accessibility so renderers in other assemblies can call them.

See [ASTLowerer/Design.md](../ASTLowerer/Design.md) for generation of those calls,
[GeneratedCode.md](../ASTLowerer/GeneratedCode.md) for examples, and the
[architecture overview](../Design.md) for the complete compilation and rendering
workflow.

## Key types

Each render owns its writing and attribute-resolution state and uses the caller's
options. Runtime helpers operate on evaluated values and content; template
structure and source resolution belong to compilation.

Attribute items, content segments, and filter arguments enter through ordered
read-only list interfaces. Callers can supply arrays or other list implementations.

| Type | Purpose |
| --- | --- |
| [HtmlWriter](HtmlWriter.cs) | Writes UTF-8 markup under PUG conventions while preserving caller ownership of the output stream. |
| [HtmlWriterExtensions / AttributeWritingFlags](HtmlWriterExtensions.cs) | Writes escaped or trusted content and resolves explicit attributes and spreads. |
| [Attribute](Attribute.cs) | Creates items for explicit attributes and adapts dictionaries, JSON members, and readable C# properties through [spreads](Attribute.Spread.cs). |
| [AttributeItem / AttributeItemFlags](AttributeItem.cs) | Carry attribute contributions and their escaping and value-presence semantics from lowering to rendering. |
| [FilterHelpers](FilterHelpers.cs) | Connect template filter content and arguments to callbacks supplied in render options. |
| [IEnumerableExtensions](IEnumerableExtensions.cs) | Adapts sequences and dictionaries to the value or key/value shape required by generated `each` loops. |
| [MixinBlock](MixinBlock.cs) | Makes optional caller content available to a mixin through a presence check and awaitable invocation. |

The lowerer determines which operations a template requires. These helpers own
the corresponding output conventions and value-handling behavior, keeping
runtime-compiled and source-generated templates consistent.

## Writing and escaping

`HtmlWriter` writes UTF-8 without a byte-order mark and supports non-seekable
streams. Finishing a render flushes the writer and leaves the caller's stream
open. Element names must be valid XML qualified names; attribute names follow
HTML-specific validation. XML namespace processing is disabled.

Empty elements use the `>` or `/>` form requested by the render implementation.
Boolean attributes may use a valueless form.

`WriteContent` escapes values; `WriteTrustedContent` writes them raw. Both convert
null to empty text and format `IFormattable` values with invariant culture.
Each attribute contribution retains its escaping policy when merged with other
values. Filter results are written raw.

## Attribute resolution

Attribute contributions, including dictionary spreads, retain template source
order. Valueless syntax and explicit values remain distinct: `disabled` is
valueless, while `disabled=null` has an explicit value and is omitted.
Explicit `false` is also omitted; `true`
produces a boolean attribute. Boolean output is `disabled` in terse mode or
`disabled="disabled"` otherwise.

| Attribute | Resolution |
| --- | --- |
| `class` | Merge matching contributions in source order, separating values with spaces. Collections contribute their non-null items. |
| `style` | Merge text and dictionary entries with semicolon separators. Dictionary entries become `key:value;`; formattable values use invariant culture. |
| Other names | Later explicit items or spread entries replace earlier items with the same name, including replacement with an omitted value. |

Class and style are emitted first. For either merged attribute, valueless or true
contributions produce a boolean attribute only when no non-boolean contribution
is written. Ordinary attributes follow after duplicate resolution. Escaping is
applied while writing, after values have been evaluated and resolved.

## Filters, iteration, and mixin blocks

- **Filters.** The render options' registry determines how template filter names
  match callbacks. Each callback receives the complete filter content, named arguments in source
  order, and the render's cancellation token. Repeated names are preserved
  so each filter controls its duplicate-handling policy. Callbacks may be
  asynchronous, and their results are written without escaping. A missing filter throws
  `KeyNotFoundException`. Filtered includes arrive as literal content already
  captured during compilation; the helper performs no source-file reads.
- **Iteration.** Helpers expose dictionary values or key/value pairs and sequence
  values or index/value pairs. Matching typed key/value sequences also supply
  their own keys. Sequence indexes are zero-based integers, and
  requested types must be compatible with the source. Enumeration is lazy; the
  render implementation owns the loop body and optional empty-source branch.
- **Mixin blocks.** A mixin can check whether caller content is present and await
  its rendering. Invoking a block requires supplied caller content; an absent
  block is meaningful and must be checked before invocation.

## JSON model ownership

`JsonModel` builds a read-only graph from a string or UTF-8 stream and releases
the parsing document before construction returns. The caller retains ownership
of the stream. Model copies and concurrent renders can share the graph.

The model applies its naming function once per property and its case rule at
every nesting level. Templates access the graph through a dynamic property.
JSON objects implement read-only `IDictionary`. Iteration and attribute spreads
use the same dictionary and its normalized keys.
Typed iteration uses the same scalar conversions as dynamic access.
JSON scalars own their dynamic conversions so a source-generated template can
iterate ordinary CLR collections under Native AOT.

## Failures and ownership

Rendering failures propagate through the render's `ValueTask`: examples include
invalid names, incompatible iteration casts, unsupported sequence key types, and
exceptions from template expressions or filter callbacks. Rendering writes
progressively, so output already written is not rolled back on failure. The
render owns its writer's lifetime, including cleanup on failure; the caller
retains ownership of the output stream and supplied data.
