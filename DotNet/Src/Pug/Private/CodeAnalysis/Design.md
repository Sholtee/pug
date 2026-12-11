# Code Analysis Design

CodeAnalysis provides shared Roslyn operations for lexing embedded C#, lowering
templates, compiling renderers, and publishing generated sources. Callers use
these helpers within their own stages; the module does not coordinate template
processing or own a compilation.

## Key components

| Component | Purpose |
| --- | --- |
| [SyntaxFactoryHelpers](SyntaxFactoryHelpers.cs) and [ExpressionSyntaxExtensions](ExpressionSyntaxExtensions.cs) | Construct C# syntax used by lowering and source generation. |
| [LiteralValue](LiteralValue.cs) | Defines the supported constant inputs for syntax construction. |
| [ITypeSymbolExtensions](ITypeSymbolExtensions.cs) | Inspects model types and their readable properties for source generation. |
| [CSharpParseOptionsExtensions](CSharpParseOptionsExtensions.cs) | Supplies shared latest-version and minimum-version C# parse options. |
| [DiagnosticExtensions](DiagnosticExtensions.cs) | Adapts Roslyn diagnostics and their locations for PUG consumers. |
| [SourceProductionContextExtensions](SourceProductionContextExtensions.cs) | Publishes generated syntax and diagnostics through Roslyn's generation context. |