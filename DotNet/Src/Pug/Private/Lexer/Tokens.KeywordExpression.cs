/********************************************************************************
* Tokens.KeywordExpression.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    /// <summary>
    /// Base type for keyword tokens that capture a C# expression from their source line.
    /// </summary>
    internal abstract record KeywordExpressionToken : ExpressionToken
    {
        /// <summary>
        /// Finds the expression start after a matching keyword and any inline whitespace.
        /// </summary>
        protected static bool TryReadExpressionStart(SourceReader source, string keyword, int offset, out int start)
        {
            start = 0;

            if (!source.Read(offset, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return false;

            int
                keywordEnd = offset + keyword.Length,
                next = source.Peek(keywordEnd);

            if (next is not (-1 or '(') && c_whitespaceCharacters.AsSpan().IndexOf((char) next) < 0)
                return false;

            start = keywordEnd + source.Skip(keywordEnd, c_inlineWhitespaceCharacters);
            return true;
        }
    }
}
