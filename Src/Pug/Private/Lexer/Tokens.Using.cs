/********************************************************************************
* Tokens.Using.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.Lexer
{
    using CodeAnalysis;

    /// <summary>
    /// Represents a C# namespace import declared in the template preamble.
    /// </summary>
    internal sealed record UsingToken : KeywordValueToken<NameSyntax>
    {
        private const string c_keyword = "using";

        #region Private
        private static NameSyntax ParseNamespace(LexerState state, string value, int valueStart)
        {
            SourceReader source = state.Source;
            NameSyntax name = SyntaxFactory.ParseName(value, offset: 0, consumeFullText: true);

            if (!ValidateKeywordValue(state, c_keyword, value, valueStart))
                return name;

            foreach (RoslynDiagnostic diagnostic in name.GetDiagnostics())
            {
                if (diagnostic.Severity is not RoslynDiagnosticSeverity.Error)
                    continue;

                state.Diagnostics.AddLexerError
                (
                    diagnostic,
                    source.GetLocation(valueStart + diagnostic.GetSourceOffset(name)),
                    source.Document
                );
            }

            return name;
        }
        #endregion

        public static TokenizationResult TryTokenize(LexerState state, out UsingToken token)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out string value, out int valueStart, out int tokenEnd))
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            token = new UsingToken
            {
                Value = ParseNamespace(state, value, valueStart),
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} ");
            output.Write(Value.ToFullString());
        }
    }
}
