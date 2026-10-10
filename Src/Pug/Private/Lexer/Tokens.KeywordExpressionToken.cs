/********************************************************************************
* Tokens.KeywordExpressionToken.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Base type for keyword tokens that capture a C# expression from their source line.
    /// </summary>
    internal abstract record KeywordExpressionToken : ExpressionToken
    {
        #region Private
        private static TokenizationResult TryReadKeywordExpression
        (
            LexerState state,
            string keyword,
            int offset,
            bool allowBlockExpansion,
            out CSharpSyntax<ExpressionSyntax> expression,
            out int tokenEnd
        )
        {
            expression = null!;
            tokenEnd = 0;
            SourceReader source = state.Source;

            if (!source.Read(offset, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            int
                keywordEnd = offset + keyword.Length,
                next = source.Peek(keywordEnd);

            if (next is not (-1 or '(') && c_whitespaceCharacters.AsSpan().IndexOf((char) next) < 0)
                return TokenizationResult.NoMatch;

            if (!TryReadExpression
            (
                state,
                keywordEnd + source.Skip(keywordEnd, c_inlineWhitespaceCharacters),
                consumeFullText: !allowBlockExpansion,
                out expression!,
                out tokenEnd
            ))
                return TokenizationResult.Error;

            if (allowBlockExpansion)
            {
                tokenEnd += source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

                if (!source.IsEndOfLine(tokenEnd) && source.Peek(tokenEnd) is not ':')
                {
                    state.Diagnostics.AddError
                    (
                        Resources.ValueToken_InvalidExpression,
                        source.GetLocation(tokenEnd),
                        source.Document
                    );
                    return TokenizationResult.Error;
                }
            }

            return TokenizationResult.Matched;
        }
        #endregion

        protected static TokenizationResult TryReadKeywordExpression(LexerState state, string keyword, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd) =>
            TryReadKeywordExpression(state, keyword, 0, false, out expression, out tokenEnd);

        protected static TokenizationResult TryReadBlockKeywordExpression(LexerState state, string keyword, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd) =>
            TryReadKeywordExpression(state, keyword, 0, true, out expression, out tokenEnd);

        protected static TokenizationResult TryReadBlockKeywordExpression
        (
            LexerState state,
            string keyword,
            int offset,
            out CSharpSyntax<ExpressionSyntax> expression,
            out int tokenEnd
        ) => TryReadKeywordExpression(state, keyword, offset, true, out expression, out tokenEnd);
    }
}
