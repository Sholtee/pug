# Source Generator Design

## Purpose

Source generation supplies template and data-type metadata from the consuming
compilation to the shared AST lowerer, then emits a public template catalog.
The shared lowering contract is documented in
[ASTLowerer/Design.md](../ASTLowerer/Design.md), and source-generator output is
documented in [GeneratedCode.md](GeneratedCode.md).

## Lowering request

A source generator supplies the `ITypeSymbol` resolved from the consuming
compilation and a stable template identity, and does not create a
`CompilationContext`. `LoweringRequest.CreateForSourceGeneration` derives both
the emitted type syntax and data-property metadata from that symbol.

Source generation must supply a stable identity combining the template path
and fully qualified target type. A missing identity is rejected because
randomness would break deterministic builds and incremental caching. The
shared [holder-naming policy](../ASTLowerer/Design.md#lowering-request) produces
the deterministic implementation holder name.

Source generation passes `null` to `DocumentLowerer.Lower` for the compilation
context. Lowering creates the same generated type syntax without collecting
runtime metadata references; Roslyn already manages the consuming compilation's
references.

## High-level flow

```text
Assembly attribute path + data type + export member name
   -> normalized stable identity + ITypeSymbol
   -> LoweringRequest.CreateForSourceGeneration
   -> TypeSyntax + readable property metadata
   -> deterministic generated holder name
   -> DocumentLowerer.Lower(..., null)
   -> TemplateCatalogEmitter.Emit(member name, data type, holder name)
   -> TemplateCatalogEmitter.EmitMetadata() once per compilation
   -> internal Pug.Generated implementation + public partial Pug.Templates fragment
```

## Catalog emission

The source-generation orchestration layer separately invokes
`TemplateCatalogEmitter` for each validated export. `DocumentLowerer` emits
only the implementation holder and render method; it does not accept catalog
options or contain source-generator-only behavior. Runtime compilation calls
`DocumentLowerer` directly and therefore never emits `Pug.Templates`.

The catalog emitter produces one independent partial catalog fragment per
validated assembly declaration and caches a direct method-group delegate. It also produces one
empty metadata fragment per compilation when at least one valid template exists. Keeping the
type-level attributes on that dedicated fragment avoids duplicate attributes while preserving
independent per-template catalog output, as shown in
[GeneratedCode.md](GeneratedCode.md#template-catalog).

## Verification strategy

A source-generator test should verify that lowering with a `null` context
succeeds and produces the expected type syntax without attempting reference
collection.
