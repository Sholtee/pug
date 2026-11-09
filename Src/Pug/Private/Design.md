# PUG Architecture

PUG compiles templates containing markup and embedded C# into asynchronous render
delegates. Runtime compilation and build-time source generation share the same
template pipeline; rendering executes the resulting C# with model data and writes
markup to a caller-owned stream.

## Workflow

```mermaid
flowchart TD
    runtimeInput["Text, stream, or file + model type"] --> runtime["TemplateCompiler"]
    buildInput["Template attributes + AdditionalFiles"] --> generator["PugSourceGenerator"]

    subgraph shared["Shared template pipeline"]
        compose["Composition + lexer: resolve sources and compose typed tokens"]
        parse["Parser: build the Document AST"]
        lower["AST lowerer: translate template behavior into C#"]
        compose --> parse --> lower
    end

    runtime --> compose
    generator --> compose
    settings["Model shape + code-generation options"] --> lower
    lower -->|Runtime| emit["Compile and load a renderer"]
    lower -->|Build time| publish["C# sources + Pug.Templates catalog"]
    publish --> build["Consumer C# compilation"]
    emit --> renderer["AsyncRenderDelegate#60;TModel#62;"]
    build --> renderer
    options["Render options: model, filters, formatting"] --> render["Render the template"]
    renderer --> render
    render --> helpers["Runtime helpers: HtmlWriter, attributes, filters, iteration"]
    helpers --> output["UTF-8 markup in the output stream"]
```

Runtime compilation creates a new assembly for each call; callers retain render
delegates for reuse. The incremental source generator can reuse unchanged results.
Neither path needs to read or parse templates while rendering.

## Module boundaries

| Module | Responsibility |
| --- | --- |
| [Lexer](Lexer/Design.md) | Recognizes indentation, markup, and embedded C#; emits typed tokens with source spans. |
| [Composition](Composition/Design.md) | Resolves includes and inheritance through the caller's source factory, reuses eligible source and fragment results, and reports complete tokens, namespace imports, and dependencies. |
| [Parser](Parser/Design.md) | Converts the composed stream into typed nodes and blocks without source I/O. |
| [AST lowerer](ASTLowerer/Design.md) | Translates template behavior and the model shape into C#, preserving source mappings. |
| [Code analysis](CodeAnalysis/Design.md) | Supplies the template pipeline with shared Roslyn syntax, symbol, parse-option, diagnostic, and source-publication services. |
| [Compiler](Compilation/Design.md) | Collects metadata references, emits and loads runtime assemblies, and binds render delegates. |
| [Source generator](SourceGeneration/Design.md) | Tracks build inputs, publishes implementations and catalog exports, and reports build diagnostics. |
| [Runtime helpers](Runtime/Design.md) | Implement markup writing, attribute handling, filters, mixin blocks, and iteration used by generated code. |
| [Polyfills](Polyfills/Design.md) | Supply internal compiler compatibility types missing from the library's target framework. |

## Compilation and rendering

- **Runtime compilation.** `TemplateCompiler` accepts text, a stream, or a file.
  `CompilationOptions` supplies source access, additional assembly references,
  code-generation settings, and the assembly loader.
  The compiler returns a render delegate ready to use with that model type.
- **Build-time generation.** Assembly-level `PugTemplateAttribute` declarations
  identify templates and model types. Sources, including layouts and includes,
  come from registered `AdditionalFiles`. The generator contributes C# sources
  and a `Pug.Templates` catalog to the consumer's compilation, which owns assembly
  references and C# compilation.
- **Rendering.** The caller supplies the stream, model (when required), and cancellation
  token in a render request. Reusable `RenderOptions` select filters and pretty-printing.
  Rendering evaluates template C# against model data and uses runtime helpers to write markup. The delegate returns a `ValueTask` and leaves the output
  stream open.

Compilation fixes the template structure and model type; each render supplies the
data and output destination. Includes and inheritance are resolved during
compilation, while filter callbacks run during rendering, including filters over
literal content captured from included files.

## State and diagnostics

Each pipeline operation owns its working state. Shared grammar and lowering
rules support independent operations, while intermediate results preserve source
identity. Runtime compilers own metadata and template composition caches. Source
generation shares a composition cache within each input snapshot and can reuse
unchanged parsing and lowering results across updates. Composition caches retain
referenced-template tokenization and completed include fragments, including their
literal content, within a stable source snapshot. Reuse must preserve each
entry's dependencies, source locations, and cycle diagnostics. See the
[composition caching contract](Composition/Design.md#state-and-lifetime)
for source-stability and lifetime constraints.

Lexing, composition, and parsing failures carry PUG source diagnostics. Lowering
preserves embedded C# locations, so later C# errors can
point back to the original template, include, or layout. Runtime compilation
exposes failures as exceptions; source generation reports diagnostics to Roslyn.
Each source diagnostic carries an internal origin identifying the stage that
produced it: lexer, composition, parser, lowering, or compilation.
See the module docs for the detailed ownership, caching, and diagnostic contracts.
