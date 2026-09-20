# Runtime Design

The runtime layer implements the writing and execution helpers called by generated
render methods. Runtime-compiled and source-generated templates use the same
helpers. These implementation types have public accessibility so generated code
in other assemblies can call them.

See [ASTLowerer/Design.md](../ASTLowerer/Design.md) for generation of those calls,
[GeneratedCode.md](../ASTLowerer/GeneratedCode.md) for examples, and the
[architecture overview](../Design.md) for the complete compilation and rendering
workflow.

## Key types

Each render creates its own writer and executes its generated body with the
caller's options. Attribute resolution and filter argument construction use local
working state. The runtime helpers do not retain template ASTs or compiled-renderer
caches.

| Type | Purpose |
| --- | --- |
| [HtmlWriter](HtmlWriter.cs) | Adapts `XmlTextWriter` to PUG markup conventions and writes UTF-8 without owning the output stream. |
| [HtmlWriterExtensions](HtmlWriterExtensions.cs) | Writes escaped or trusted content and resolves explicit attributes and spreads. |
| [AttributeItem / AttributeItemFlags](AttributeItem.cs) | Preserve evaluated attribute values, spread entries, escaping policy, and the distinction between valueless and explicitly valued syntax. |
| [FilterHelpers](FilterHelpers.cs) | Builds filter input and arguments, invokes the registered callback, and writes its result. |
| [IEnumerableExtensions](IEnumerableExtensions.cs) | Adapts sequences and dictionaries to the value or key/value shape required by generated `each` loops. |
| [MixinBlock](MixinBlock.cs) | Wraps an optional caller-content callback with a presence check and an awaitable interface. |

## Writing and escaping

`HtmlWriter` disables XML namespace processing and wraps a buffered `StreamWriter`
using UTF-8 without a byte-order mark. Disposing the writer flushes output while
leaving the caller's stream open. Element names are checked as XML qualified names;
attribute names use HTML-specific validation.

`WriteEmptyElement` emits either `>` or `/>`, as requested by generated code. An
intermediate text writer suppresses `XmlTextWriter`'s normal closing text while
allowing its element stack to advance, then writes the required suffix. This also
works with non-seekable streams. Boolean attributes can use a valueless form.

`WriteContent` escapes values; `WriteTrustedContent` writes them raw. Both convert
null to empty text and format `IFormattable` values with invariant culture.
Attribute items carry their own escaping flag, which remains attached to each
contribution during merging. Filter results are written raw.

## Attribute resolution

The lowerer supplies an ordered `AttributeItem[]`, including dictionary spreads.
`HasValue` records source syntax: `disabled` is valueless, while `disabled=null`
has an explicit value and is omitted. Explicit `false` is also omitted; `true`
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

- **Filters.** `FilterHelpers` concatenates body segments and builds a named-argument
  dictionary; later arguments replace earlier arguments with the same name. It
  resolves the callback from the render options' filter registry, awaits it, and
  writes its result without escaping. A missing filter throws
  `KeyNotFoundException`. Filtered includes arrive as literal content already
  captured during compilation; the helper performs no source-file reads.
- **Iteration.** `Each<TKey, TValue>` yields typed dictionary entries, casts
  non-generic dictionary entries, or pairs sequence values with zero-based integer
  indexes. Sequences require `TKey` to be `int`. `Each<TValue>` yields non-generic
  dictionary values or casts the source's elements. Enumeration is lazy; generated
  code owns the loop body and optional empty-source branch.
- **Mixin blocks.** `MixinBlock` wraps a `Func<ValueTask>`. Its boolean conversion
  tests whether caller content exists, and awaiting it invokes that callback.
  Awaiting a block requires a supplied callback; a default block has no content.

## Failures and ownership

Rendering failures propagate through the render's `ValueTask`: examples include
invalid names, incompatible iteration casts, unsupported sequence key types, and
exceptions from template expressions or filter callbacks. Rendering writes
progressively, so output already written is not rolled back on failure. The
generated method disposes its writer on exit; the caller retains ownership of the
output stream and supplied data.
