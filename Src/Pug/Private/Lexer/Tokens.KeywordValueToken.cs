/********************************************************************************
* Tokens.KeywordValueToken.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Base type for keyword tokens that capture a raw value or expression from their source line.
    /// </summary>
    internal abstract record KeywordValueToken : ValueToken
    {
        protected static bool TryReadKeywordValue(SourceReader source, string keyword, out string value, out int tokenEnd)
        {
            value = string.Empty;
            tokenEnd = 0;

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return false;

            switch (source.Peek(keyword.Length))
            {
                case ' ':
                    break;

                case int _ when source.IsEndOfLine(keyword.Length):
                    tokenEnd = keyword.Length;
                    return true;

                default:
                    return false;
            }

            int valueStart = keyword.Length + source.Skip(keyword.Length, " ");
            ReadOnlySpan<char> rawValue = source.ReadUntil(valueStart, "\r\n");

            value = rawValue.ToString().Trim();
            tokenEnd = valueStart + rawValue.Length;

            return true;
        }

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

            value = ReadExpression(source, valueStart, "\r\n", out tokenEnd).ToString().Trim();
            if (value.Length is 0)
                throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

            return true;
        }
    }
}
