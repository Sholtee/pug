/********************************************************************************
* Tokens.Using.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis;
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
    internal sealed record UsingToken : KeywordValueToken<CSharpSyntax<NameSyntax>>
    {
        #region Private
        private const string c_keyword = "using";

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

        /// <summary>
        /// Gets the key for merging and sorting imports independently of the original spacing.
        /// </summary>
        public required string NormalizedName { get; init; }

        public static TokenizationResult TryTokenize(LexerState state, out UsingToken token)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out string value, out int valueStart, out int tokenEnd))
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            NameSyntax name = ParseNamespace(state, value, valueStart);
            token = new UsingToken
            {
                Value = new CSharpSyntax<NameSyntax>(source, valueStart, name),
                NormalizedName = name
                    .WithoutTrivia()
                    .NormalizeWhitespace()
                    .ToFullString(),
                SourceSpan = new SourceSpan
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
