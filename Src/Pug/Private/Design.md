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
        lower["AST lowerer: generate C# render implementation"]
        compose --> parse --> lower
    end

    runtime --> compose
    generator --> compose
    settings["Model shape + code-generation options"] --> lower
    lower -->|Runtime| emit["Roslyn emit + assembly loader"]
    lower -->|Build time| publish["Generated C# + Pug.Templates catalog"]
    publish --> build["Consumer C# compilation"]
    emit --> renderer["RenderDelegate / RenderDelegate{TModel}"]
    build --> renderer
    options["Render options: model, filters, formatting"] --> render["Invoke generated render method"]
    renderer --> render
    render --> helpers["Runtime helpers: HtmlWriter, attributes, filters, iteration"]
    helpers --> output["UTF-8 markup in the output stream"]
```

The diagram shows generation of a new implementation. Runtime compilation can
optionally reuse a named renderer, and the incremental source generator can reuse
unchanged results. Neither path needs to read or parse templates while rendering.

## Module boundaries

| Module | Responsibility |
| --- | --- |
| [Lexer](Lexer/Design.md) | Recognizes indentation, markup, and embedded C#; emits typed tokens with source spans. |
| [Composition](Composition/Design.md) | Opens sources through the caller's factory, resolves includes and inheritance, and eagerly collects tokens and namespace imports. |
| [Parser](Parser/Design.md) | Converts the composed stream into typed nodes and blocks without source I/O. |
| [AST lowerer](ASTLowerer/Design.md) | Converts the AST and model shape into Roslyn syntax, including render scaffolding and source mappings. |
| [Code analysis](CodeAnalysis/) | The `Pug.CodeAnalysis` namespace supplies shared Roslyn syntax construction, symbol inspection, and diagnostic transformations to lowering and source generation; it is supporting infrastructure rather than a pipeline stage. |
| [Compiler](Compilation/Design.md) | Collects metadata references, emits and loads runtime assemblies, and binds render delegates. |
| [Source generator](SourceGeneration/Design.md) | Tracks build inputs, publishes implementations and catalog exports, and reports build diagnostics. |
| [Runtime helpers](Runtime/Design.md) | Implement markup writing, attribute handling, filters, mixin blocks, and iteration used by generated code. |

## Compilation and rendering

- **Runtime compilation.** `TemplateCompiler` accepts text, a stream, or a file.
  `CompilationOptions` supplies source access, additional assembly references,
  code-generation settings, the assembly loader, and optional named-renderer reuse.
  Roslyn compiles the generated syntax into an in-memory assembly; the compiler
  binds its static render method to a delegate.
- **Build-time generation.** Assembly-level `PugTemplateAttribute` declarations
  identify templates and model types. Sources, including layouts and includes,
  come from registered `AdditionalFiles`. The generator emits implementation
  holders and a `Pug.Templates` catalog into the consumer's compilation, which owns
  assembly references and C# compilation.
- **Rendering.** The caller invokes a delegate with an output stream and `RenderingOptions`
  or `RenderingOptions<TModel>`. Generated code reads model properties, executes template
  C#, and uses runtime helpers to write markup. Filters and pretty-printing are
  selected per render. The delegate returns a `ValueTask` and leaves the output
  stream open.

Compilation fixes the template structure and model type; each render supplies the
data and output destination. Includes and inheritance are resolved during
compilation, while filter callbacks run during rendering, including filters over
literal content captured from included files.

## State and diagnostics

Shared lexer modes and lowering rules are reusable. Each composition, parse, and
lowering operation owns its mutable working state; intermediate results retain
source identity and embedded C# spans. Runtime metadata collection belongs to the
individual compilation. Assembly reuse and incremental build caching are owned
by their respective orchestration layers.

Lexing, composition, and parsing failures carry PUG source diagnostics. Lowering
preserves embedded C# locations with `#line` directives, so later C# errors can
point back to the original template, include, or layout. Runtime compilation
exposes failures as exceptions; source generation reports diagnostics to Roslyn.
See the module docs for the detailed ownership, caching, and diagnostic contracts.
