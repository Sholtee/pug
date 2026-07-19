/********************************************************************************
* Tokens.KeywordExpressionToken.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Base type for keyword tokens that capture a C# expression from their source line.
    /// </summary>
    internal abstract record KeywordExpressionToken : ExpressionToken
    {
        protected static bool TryReadKeywordExpression(SourceReader source, string keyword, out string value, out int tokenEnd, int offset = 0)
        {
            ReadOnlySpan<char> candidate = source.ReadUntil(offset, " \t(\r\n");
            if (!candidate.Equals(keyword, StringComparison.Ordinal))
            {
                value = string.Empty;
                tokenEnd = 0;
                return false;
            }

            int
                keywordEnd = offset + keyword.Length,
                valueStart = keywordEnd + source.Skip(keywordEnd, " \t");

            value = ReadExpression(source, valueStart, out tokenEnd, consumeFullText: true).Trim();
            if (value.Length is 0)
                throw new LexerException(Resources.ValueToken_InvalidExpression, source.GetLocation(valueStart));

            return true;
        }
    }
}
