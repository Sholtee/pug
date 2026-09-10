/********************************************************************************
* Tokens.KeywordExpressionToken.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Base type for keyword tokens that capture a C# expression from their source line.
    /// </summary>
    internal abstract record KeywordExpressionToken : ExpressionToken
    {
        #region Private
        private static bool TryReadKeywordExpression
        (
            SourceReader source,
            string keyword,
            int offset,
            bool allowBlockExpansion,
            out CSharpSyntax<ExpressionSyntax> expression,
            out int tokenEnd
        )
        {
            if (!source.ReadUntil(offset, c_whitespaceCharacters + "(").Equals(keyword, StringComparison.Ordinal))
            {
                expression = default;
                tokenEnd = 0;
                return false;
            }

            int keywordEnd = offset + keyword.Length;

            expression = ExpressionReader.Read
            (
                source,
                keywordEnd + source.Skip(keywordEnd, c_inlineWhitespaceCharacters),
                consumeFullText: !allowBlockExpansion,
                out tokenEnd
            );

            if (allowBlockExpansion)
            {
                tokenEnd += source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

                if (!source.IsEndOfLine(tokenEnd) && source.Peek(tokenEnd) is not ':')
                    throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(tokenEnd), source.Document);
            }

            return true;
        }
        #endregion

        protected static bool TryReadKeywordExpression
        (
            SourceReader source,
            string keyword,
            out CSharpSyntax<ExpressionSyntax> expression,
            out int tokenEnd
        ) =>
            TryReadKeywordExpression(source, keyword, 0, false, out expression, out tokenEnd);

        protected static bool TryReadBlockKeywordExpression
        (
            SourceReader source,
            string keyword,
            out CSharpSyntax<ExpressionSyntax> expression,
            out int tokenEnd
        ) =>
            TryReadKeywordExpression(source, keyword, 0, true, out expression, out tokenEnd);

        protected static bool TryReadBlockKeywordExpression
        (
            SourceReader source,
            string keyword,
            int offset,
            out CSharpSyntax<ExpressionSyntax> expression,
            out int tokenEnd
        ) => TryReadKeywordExpression(source, keyword, offset, true, out expression, out tokenEnd);
    }
}
