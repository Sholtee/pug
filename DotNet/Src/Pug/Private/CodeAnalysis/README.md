# Code analysis

## Module purpose

The lexer, [parser](../Parser/README.md), [lowerer](../ASTLowerer/README.md)
and compilers share these helpers to work with Roslyn syntax, inspect model
types and report errors at their PUG source locations.

## Key types

| Type | Role |
| --- | --- |
| [CSharpParseOptionsExtensions](CSharpParseOptionsExtensions.cs) | Provides shared C# language version settings. |
| [TypeExtensions](TypeExtensions.cs) | Inspects runtime model hierarchies and reflected type names. |
| [ITypeSymbolExtensions](ITypeSymbolExtensions.cs) | Finds readable model properties on Roslyn symbols at build time. |
| [DataPropertyFlags](DataPropertyFlags.cs) | Classifies model properties for lowering. |
| [SyntaxFactoryHelpers](SyntaxFactoryHelpers.cs) | Builds C# syntax and checks that identifiers retain their requested names. |
| [ExpressionSyntaxExtensions](ExpressionSyntaxExtensions.cs) | Builds expressions that access a member by name. |
| [StatementSyntaxExtensions](StatementSyntaxExtensions.cs) | Finds the first `goto` or escaping `break`, `continue` or `return` in an unbuffered statement. |
| [DiagnosticExtensions](DiagnosticExtensions.cs) | Converts Roslyn diagnostics while preserving their codes, severity and source locations. |
| [SourceProductionContextExtensions](SourceProductionContextExtensions.cs) | Publishes generated C# and reports diagnostics to Roslyn. |