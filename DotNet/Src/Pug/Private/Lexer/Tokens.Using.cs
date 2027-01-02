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

        private static NameSyntax ParseNamespace(LexerState state, KeywordValue value)
        {
            SourceReader source = state.Source;
            NameSyntax name = SyntaxFactory.ParseName(value.Text, offset: 0, consumeFullText: true);

            if (!ValidateKeywordValue(state, c_keyword, value))
                return name;

            foreach (RoslynDiagnostic diagnostic in name.GetDiagnostics())
            {
                if (diagnostic.Severity is not RoslynDiagnosticSeverity.Error)
                    continue;

                state.Diagnostics.AddLexerError
                (
                    diagnostic,
                    source.GetLocation(value.ValueStart + diagnostic.GetSourceOffset(name)),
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

            if (!TryReadKeywordValue(source, c_keyword, out KeywordValue value))
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            NameSyntax name = ParseNamespace(state, value);
            token = new UsingToken
            {
                Value = new CSharpSyntax<NameSyntax>(source, value.ValueStart, name),
                NormalizedName = name
                    .WithoutTrivia()
                    .NormalizeWhitespace()
                    .ToFullString(),
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(value.TokenEnd)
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
