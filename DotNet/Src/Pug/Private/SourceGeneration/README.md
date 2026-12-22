# Source generation

## Module purpose

The Roslyn source generator turns templates declared with
[`PugTemplate`](../../Public/PugTemplateAttribute.cs) into C# renderers at
build time. The project compiles them alongside the
[generated `Pug.Templates` catalog](GeneratedCode.md).

## Key types

| Type | Role |
| --- | --- |
| [PugSourceGenerator](PugSourceGenerator.cs) | Publishes C# and reports errors at the template source or current declaration, even on reuse. |
| [GeneratorOptions](GeneratorOptions.cs) | Reads MSBuild properties and records one `PUG903` diagnostic per invalid setting. These diagnostics have no source location. |
| [TemplateDeclaration](TemplateDeclaration.cs) | Resolves paths relative to the declaring C# file. Export and getter names are case-sensitive. Conflicts point to the later declaration. |
| [AdditionalTemplateFiles](AdditionalTemplateFiles.cs) | Resolves templates, layouts and includes from `AdditionalFiles` and maps Pug.NET diagnostics to source offsets. Duplicate normalized paths are unavailable. |
| [TemplateGeneration](TemplateGeneration.cs) | Reuses [composition](../Composition/README.md) across C# edits that preserve template paths and model shapes. Tracks dependencies and options to reuse the [lowered implementation](../ASTLowerer/README.md). |
| [TemplateCatalogEmitter](TemplateCatalogEmitter.cs) | Exposes each successful export as a named render delegate. |

## Workflow

```mermaid
flowchart TD
    declarations["PugTemplate declarations"] --> resolve["Check name conflicts and project boundaries"]
    files["AdditionalFiles"] --> resolve
    resolve -->|Invalid declaration or unreadable entry| diagnostics["Report diagnostics to Roslyn"]
    resolve -->|Template and model| inputs{"Inputs and dependencies unchanged?"}
    inputs -->|Yes| reuse["Reuse the previous result"]
    inputs -->|No| generate["Compose, parse and lower the template"]
    generate --> result["TemplateGeneration"]
    reuse --> result
    result --> diagnostics
    result -->|Success| emit["Emit one implementation per template and model"]
    emit --> catalog["Add each alias to Pug.Templates"]
```
