/********************************************************************************
* Tokens.Using.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents a C# namespace import declared in the template preamble.
    /// </summary>
    internal sealed record UsingToken : KeywordValueToken<NameSyntax>
    {
        private const string c_keyword = "using";

        #region Private
        private static bool TryParseNamespace(LexerState state, string value, int valueStart, [NotNullWhen(true)] out NameSyntax? name)
        {
            SourceReader source = state.Source;
            name = SyntaxFactory.ParseName
            (
                value,
                offset: 0,
                consumeFullText: true
            );

            int? errorOffset = name.IsMissing
                ? 0
                : name
                    .GetDiagnostics()
                    .FirstOrDefault(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)?
                    .Location.SourceSpan.Start;

            if (errorOffset is { } offset)
            {
                if (offset is 0 && name.Span.End > 0)
                {
                    ReadOnlySpan<char> trailingValue = value.AsSpan(name.Span.End);
                    int trailingTokenOffset = name.Span.End + trailingValue.Length - trailingValue.TrimStart().Length;

                    // Roslyn may attach an unexpected trailing token as skipped trivia and
                    // report the diagnostic on the valid expression at offset zero. Point at
                    // the first non-whitespace character after that parsed expression instead.
                    if (trailingTokenOffset < value.Length)
                        offset = trailingTokenOffset;
                }

                state.Diagnostics.AddError
                (
                    Resources.UsingToken_InvalidNamespace,
                    // Adding start converts the selected input-relative offset to a SourceReader offset.
                    source.GetLocation(valueStart + offset),
                    source.Document
                );
                name = null;
                return false;
            }

            return true;
        }
        #endregion

        public static TokenizationResult TryTokenize(LexerState state, out UsingToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out string value, out int valueStart, out int tokenEnd))
                return TokenizationResult.NoMatch;

            if (!ValidateKeywordValue(state, c_keyword, value, valueStart))
                return TokenizationResult.Error;

            if (!TryParseNamespace(state, value, valueStart, out NameSyntax? name))
                return TokenizationResult.Error;

            token = new UsingToken
            {
                Value = name,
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
