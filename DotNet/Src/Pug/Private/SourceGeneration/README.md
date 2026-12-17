# Source generation

## Module purpose

The Roslyn source generator turns templates declared with
[`PugTemplate`](../../Public/PugTemplateAttribute.cs) into C# renderers at
build time. The project compiles them alongside the
[generated `Pug.Templates` catalog](GeneratedCode.md).

## Key types

| Type | Role |
| --- | --- |
| [PugSourceGenerator](PugSourceGenerator.cs) | Publishes C# and reports errors at the template source or current declaration, even on reuse. Configuration errors have no location. |
| [TemplateDeclaration](TemplateDeclaration.cs) | Resolves paths relative to the declaring C# file. Export and getter names are case-sensitive. Conflicts point to the later declaration. |
| [AdditionalTemplateFiles](AdditionalTemplateFiles.cs) | Resolves templates, layouts and includes from `AdditionalFiles`. Duplicate normalized paths are unavailable. |
| [TemplateGeneration](TemplateGeneration.cs) | Tracks [composition](../Composition/README.md) dependencies, C# options, diagnostics and the [lowered implementation](../ASTLowerer/README.md) for reuse. |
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
