/********************************************************************************
* Tokens.KeywordValueToken.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Base type for keyword tokens that capture the rest of their source line as a value.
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
    }
}
