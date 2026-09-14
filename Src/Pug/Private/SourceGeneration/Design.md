# Source Generator Design

## Purpose

Source generation passes template and data-type metadata from the consuming
compilation to the shared AST lowerer, then emits a public template catalog.
See [ASTLowerer/Design.md](../ASTLowerer/Design.md) for the lowering contract and
[GeneratedCode.md](GeneratedCode.md) for generator output.

## Lowering request

A source generator supplies a stable template identity and the consuming
compilation's resolved `ITypeSymbol`, without creating a `DependencyCollector`.
`LoweringRequest.CreateForSourceGeneration` derives type syntax and data-property
metadata from the symbol.

The stable identity must combine the template path and fully qualified target
type. Missing identities are rejected: randomness would break deterministic builds
and incremental caching. The shared [holder-naming policy](../ASTLowerer/Design.md#lowering-request)
produces the deterministic holder name.

Source generation passes a `null` dependency collector to `DocumentLowerer.Lower`.
It produces the same type syntax without collecting runtime metadata references;
Roslyn already manages the consuming compilation's references.

Source-generation orchestration passes Roslyn's cancellation token through
template composition, parsing, and `DocumentLowerer.Lower`. Cancellation remains
operation-scoped and is not stored in `LoweringRequest` or code-generation options.

## Code-generation options

The package exposes `PugInternalVariableNamePrefix` as a `CompilerVisibleProperty`.
Source-generation orchestration reads `build_property.PugInternalVariableNamePrefix`
from the global `AnalyzerConfigOptions`, converts it through
`CodeGenerationOptions.FromAnalyzerConfigOptions`, and passes the resulting options
to `LoweringRequest.CreateForSourceGeneration`. Missing properties retain the runtime
default, so both generation paths produce identical scaffolding unless explicitly configured.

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

Source-generation orchestration calls `TemplateCatalogEmitter` separately for
each validated export. `DocumentLowerer` emits only the holder and render method,
with no catalog options or generator-only behavior. Runtime compilation calls
it directly and never emits `Pug.Templates`.

The emitter creates an independent partial catalog fragment per validated assembly
declaration and caches a direct method-group delegate. With at least one valid
template, it also creates one empty metadata fragment per compilation. This
fragment holds type-level attributes once, keeping per-template output independent.
See [GeneratedCode.md](GeneratedCode.md#template-catalog).

## Verification strategy

Test that lowering with a `null` context succeeds, produces the expected type
syntax, and never attempts reference collection.
