/********************************************************************************
* Tokens.KeywordExpressionToken.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    /// <summary>
    /// Base type for keyword tokens that capture a C# expression from their source line.
    /// </summary>
    internal abstract record KeywordExpressionToken : ExpressionToken
    {
        protected static bool TryReadKeywordExpression(SourceReader source, string keyword, out ExpressionSyntax expression, out int tokenEnd) =>
            TryReadKeywordExpression(source, keyword, 0, out expression, out tokenEnd);

        protected static bool TryReadKeywordExpression(SourceReader source, string keyword, int offset, out ExpressionSyntax expression, out int tokenEnd)
        {
            if (!source.ReadUntil(offset, c_whitespaceCharacters + "(").Equals(keyword, StringComparison.Ordinal))
            {
                expression = null!;
                tokenEnd = 0;
                return false;
            }

            int keywordEnd = offset + keyword.Length;

            expression = ReadExpression(source, keywordEnd + source.Skip(keywordEnd, c_inlineWhitespaceCharacters), consumeFullText: true, out tokenEnd);

            return true;
        }
    }
}
