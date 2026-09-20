# Source Generator Design

`PugSourceGenerator` is a Roslyn incremental generator that turns assembly-level
`PugTemplateAttribute` declarations and registered `AdditionalFiles` into template
implementations and a public `Pug.Templates` catalog. It shares composition,
parsing, and AST lowering with runtime compilation.

See [Composition/Design.md](../Composition/Design.md) for template composition,
[ASTLowerer/Design.md](../ASTLowerer/Design.md) for the lowering contract, and
[GeneratedCode.md](GeneratedCode.md) for declaration and output examples.

## Key classes

The pipeline passes read-only snapshots between stages. Declarations, options,
and generation results are records, and the template-file index exposes read-only
access. Updates produce new snapshots, keeping cached inputs and results stable.

| Class | Purpose |
| --- | --- |
| [PugSourceGenerator](PugSourceGenerator.cs) | Connects incremental inputs, coordinates generation, and publishes sources and diagnostics. |
| [TemplateDeclaration](TemplateDeclaration.cs) | Reads and validates attributes; identifies the template path, data type, and export name. |
| [GeneratorOptions](GeneratorOptions.cs) | Reads the project directory and internal variable prefix from MSBuild configuration. |
| [AdditionalTemplateFiles](AdditionalTemplateFiles.cs) | Indexes registered template files, resolves dependencies, and maps diagnostics to source locations. |
| [TemplateGeneration](TemplateGeneration.cs) | Carries composition and lowering results, diagnostics, and the dependency fingerprints used for incremental reuse. |
| [TemplateCatalogEmitter](TemplateCatalogEmitter.cs) | Emits a catalog member for each export and shared catalog metadata. |
| [GeneratorDiagnostics](GeneratorDiagnostics.cs) | Defines the generator's diagnostic IDs and messages. |

The shared pipeline uses `LoweringRequestFactory` to describe the target data type,
`TemplateComposer` to resolve includes and inheritance, `Parser` to build the AST,
and `DocumentLowerer` to produce the C# implementation.

## Workflow

```mermaid
flowchart TD
    attributes["Assembly template attributes"] --> declarations["Read and validate declarations"]
    files["AdditionalFiles"] --> sources["Index template files"]
    config["MSBuild properties"] --> options["Read generator options"]
    options --> sources
    declarations --> compose["Resolve paths and compose each unique template / data type"]
    sources --> compose
    options --> compose
    compose --> lower["Parse and lower, or reuse the cached result"]
    lower --> output["Publish sources and diagnostics"]
    declarations --> output
    output --> implementations["Pug.Generated implementation holders"]
    output --> catalog["Pug.Templates exports and metadata"]
```

## Change tracking and caching

The IDE or build host supplies updated C# declarations and data types,
`AdditionalFiles`, and analyzer configuration through Roslyn's incremental
providers. Roslyn's generator driver retains intermediate results between updates
and reruns affected stages. An additional-file change rebuilds the shared file
index and reruns composition. Before parsing and lowering, Roslyn compares the
resulting `TemplateGeneration` records by entry path, data-type shape, variable
prefix, and dependency fingerprints. Equal records reuse the previous lowering
result, including failures, so an unrelated file edit can leave parsing and
lowering cached. Dependencies remain tracked on failure; correcting an invalid
file or registering a missing one invalidates the affected result.

`TemplateDeclaration.GenerationKey` identifies the template path and model shape
shared by export aliases. Declaration equality additionally includes the export
name, diagnostic contents, and source location, so catalog entries and diagnostics
refresh even when the lowered implementation can be reused.

## Design rules

- **Explicit inputs.** Entry templates, includes, and layouts come only from
  `AdditionalFiles`. Attribute paths are relative to the declaring C# file and
  must resolve inside the project directory.
- **Shared implementations.** Exports with the same resolved path and model shape
  share a generation key, composition, and lowering. Each alias keeps its own catalog
  member and diagnostic location; export names must be unique.
- **Configuration.** `Pug.props` exposes `MSBuildProjectDirectory` and
  `PugInternalVariableNamePrefix` to the generator. The project directory is
  required; an omitted or empty prefix uses the runtime default. Invalid
  configuration stops generation when template declarations are present.
- **Output boundary.** The lowerer produces implementation holders; the catalog
  emitter adds cached delegates and shared metadata. Output names are deterministic,
  Roslyn owns compilation references, and cancellation flows through the pipeline.

## Diagnostics

| ID | Cause | Location |
| --- | --- | --- |
| `PUG001` | Invalid declaration or resolved path | Attribute declaration |
| `PUG002` | Entry template missing from `AdditionalFiles` or unreadable | Attribute declaration |
| `PUG003` | Composition, parsing, or lowering failure | Template source, falling back to the current export declaration |
| `PUG004` | Invalid generator configuration | No source location |
| `PUG005` | Duplicate export name | Later attribute declaration |

Template diagnostics retain their severity. A declaration error does not prevent
other declarations from being processed.
