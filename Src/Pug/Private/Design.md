# PUG Architecture

PUG compiles templates containing markup and embedded C# into asynchronous render
delegates. Runtime compilation and build-time source generation share the same
template pipeline. Rendering executes the resulting C# with model data and writes
markup to a caller-owned stream.

## Workflow

```mermaid
flowchart TD
    runtimeInput["Template source + model type"] --> runtime["TemplateCompiler"]
    buildInput["Template attributes + AdditionalFiles"] --> generator["PugSourceGenerator"]

    subgraph shared["Shared template pipeline"]
        compose["Composition and lexing"]
        parse["Parse the composed tokens"]
        lower["Lower the document to C#"]
        compose -->|Available tokens| parse
        parse -->|Document free of errors| lower
    end

    runtime --> compose
    generator --> compose
    settings["Model shape + code-generation options"] --> lower
    lower -->|Runtime| compilation["Create C# compilation with required references"]
    compilation -->|GetDiagnostics| analysis["Analyze and return TemplateDiagnostics"]
    compilation -->|Compile| emit["Emit assembly and load on success"]
    emit --> result["CompilationResult#60;TModel#62;"]
    lower -->|Build time| publish["C# sources + Pug.Templates catalog"]
    publish --> build["Consumer C# compilation"]
    result -->|Success| renderer["AsyncRenderDelegate#60;TModel#62;"]
    build --> renderer
    request["RenderRequest: output stream, model, cancellation"] --> render["Render the template"]
    options["RenderOptions: filters and formatting"] --> render
    renderer --> render
    render --> helpers["Runtime helpers: HtmlWriter, attributes, filters, iteration"]
    helpers --> output["UTF-8 markup in the output stream"]
```

## Module boundaries

| Module | Responsibility |
| --- | --- |
| [Lexer](Lexer/Design.md) | Recognizes indentation, markup, and embedded C#; emits typed tokens with source spans. |
| [Composition](Composition/Design.md) | Resolves includes and inheritance through the caller's source factory and supplies available tokens, namespace imports, diagnostics, and dependencies. |
| [Parser](Parser/Design.md) | Converts the composed stream into typed nodes and blocks without source I/O. |
| [AST lowerer](ASTLowerer/Design.md) | Translates template behavior and the model shape into C#, preserving source mappings. |
| [Code analysis](CodeAnalysis/Design.md) | Supplies the template pipeline with shared Roslyn syntax, symbol, parse-option, diagnostic, and source-publication services. |
| [Compiler](Compilation/Design.md) | Collects metadata references for C# analysis or emission, loads emitted assemblies, and binds render delegates. |
| [Source generator](SourceGeneration/Design.md) | Tracks build inputs, publishes implementations and catalog exports, and reports build diagnostics. |
| [Runtime helpers](Runtime/Design.md) | Implement markup writing, attribute handling, filters, mixin blocks, and iteration used by generated code. |
| [Polyfills](Polyfills/Design.md) | Supply internal compiler compatibility types missing from the library's target framework. |

## Compilation and rendering

- **Runtime compilation.** `TemplateCompiler` accepts a `TextReader`, with
  convenience methods for text, streams, and files. `CompilationOptions`
  configures source access, C# language version, references, code generation,
  and assembly loading. `GetDiagnostics<TModel>` checks the template against
  the model type and returns `TemplateDiagnostics` without emitting or loading
  an assembly. `Compile<TModel>` returns a `CompilationResult<TModel>` with
  template diagnostics and any diagnostics reported during C# emission. Each
  successful compile loads a new assembly and supplies a reusable
  `RenderDelegate`. On template or C# errors, `IsSuccess` is false and
  `RenderDelegate` is null.
- **Build-time generation.** Assembly-level `PugTemplateAttribute` declarations
  identify templates and model types. Sources, including layouts and includes,
  come from registered `AdditionalFiles`. The generator contributes C# sources
  and `Pug.Templates` catalog entries for successfully lowered templates. The
  generator uses the consuming project's C# parse options. The consuming
  compiler supplies assembly references and checks the generated C#.
- **Rendering.** The caller supplies the output stream, model, and optional
  cancellation token in a `RenderRequest<TModel>`. Templates without model data
  use `EmptyModel`. Reusable `RenderOptions` select filters and pretty-printing.
  The delegate returns a `ValueTask` and leaves the output stream open.

Compilation fixes the template structure and model type; each render supplies the
data and output destination. Includes and inheritance are resolved during
compilation, while filter callbacks run during rendering, including filters over
literal content captured from included files.

## State and diagnostics

Each pipeline operation owns its working state. Shared grammar and lowering
rules support independent operations, while intermediate results preserve source
identity. Each runtime compiler owns its metadata and template composition caches.
It reads the entry afresh on each call and requires referenced sources to remain
stable for its lifetime. Source generation shares a composition cache within
each input snapshot and can reuse unchanged parsing and lowering results across
updates. Composition caches retain
referenced-template tokenization and completed include fragments, including their
literal content, within a stable source snapshot. Reuse must preserve each
entry's dependencies, source locations, and cycle diagnostics. See the
[composition caching contract](Composition/Design.md#state-and-lifetime)
for source-stability and lifetime constraints.

The parser checks available tokens even after lexing or composition errors, so
one operation can report independent errors together. Only an error-free
document reaches lowering. Warnings can accompany success. Diagnostics record
their originating stage internally. Embedded C# diagnostics retain their Roslyn
codes, and source mappings allow later C# diagnostics to point back to the
entry, include, or layout that supplied the code.

Runtime results preserve diagnostics in reporting order. Invalid arguments,
cancellation, and infrastructure failures such as an entry read or assembly load
failure propagate as exceptions. The source generator reports template and
generator diagnostics to Roslyn. The consuming compiler reports diagnostics
from compiling the generated C#.
