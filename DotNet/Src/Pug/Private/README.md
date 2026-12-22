# Pug.NET template pipeline

## Module purpose

Pug.NET turns a template and a model type into a reusable render delegate. Runtime
compilation and build-time source generation share the same steps for turning
Pug into C#. Each render supplies its own model and output stream.

## Key types

| Module | Key type | Role |
| --- | --- | --- |
| [Runtime compilation](Compilation/README.md) | [TemplateCompiler](../Public/Compilation/TemplateCompiler.cs) | Checks a template or compiles it into a render delegate. |
| [Source generation](SourceGeneration/README.md) | [PugSourceGenerator](SourceGeneration/PugSourceGenerator.cs) | Adds renderers and the `Pug.Templates` catalog to the consuming project. |
| [Composition](Composition/README.md) | [TemplateComposer](Composition/TemplateComposer.cs) | Resolves layouts and includes before parsing. |
| [Lexer](Lexer/README.md) | [Lexer](Lexer/Lexer.cs) | Reads each source as tokens with locations. |
| [Parser](Parser/README.md) | [Parser](Parser/Parser.cs) | Groups the composed tokens into a document tree. |
| [AST lowerer](ASTLowerer/README.md) | [DocumentLowerer](ASTLowerer/Lowerers.Document.cs) | Translates the tree into C# that renders the template. |
| [Code analysis](CodeAnalysis/README.md) | [SyntaxFactoryHelpers](CodeAnalysis/SyntaxFactoryHelpers.cs) | Builds Roslyn syntax for both compilation paths. |
| [Runtime](Runtime/README.md) | [HtmlWriter](Runtime/HtmlWriter.cs) | Writes UTF-8 markup to the caller's stream. |
| [Polyfills](Polyfills/README.md) | [Index](Polyfills/Index.cs), [Range](Polyfills/Range.cs) | Support C# features missing from .NET Standard 2.0. |

## Workflow

```mermaid
flowchart TD
    runtime["TemplateCompiler"] --> compose["Tokenize sources and resolve layouts and includes"]
    generator["PugSourceGenerator"] --> compose
    compose -->|Available tokens| parse["Parse the document"]
    parse -->|No errors| lower["Generate C# for the model type"]
    lower -->|Runtime| compiler["Compile with Roslyn"]
    compiler -->|GetDiagnostics| diagnostics["Return diagnostics without emitting an assembly"]
    compiler -->|Compile| load["Emit and load the assembly"]
    lower -->|Build time| build["Compile the generated sources with the project"]
    load --> render["Invoke the render delegate with a model and stream"]
    build -->|Pug.Templates| render
    render --> output["UTF-8 markup"]
```
