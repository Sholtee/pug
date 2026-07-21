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
        protected static bool TryReadKeywordExpression(SourceReader source, string keyword, out ExpressionSyntax expression, out int tokenEnd, int offset = 0)
        {
            ReadOnlySpan<char> candidate = source.ReadUntil(offset, " \t(\r\n");
            if (!candidate.Equals(keyword, StringComparison.Ordinal))
            {
                expression = null!;
                tokenEnd = 0;
                return false;
            }

            int
                keywordEnd = offset + keyword.Length,
                valueStart = keywordEnd + source.Skip(keywordEnd, " \t");

            expression = ReadExpression(source, valueStart, out tokenEnd, consumeFullText: true);

            return true;
        }
    }
}
