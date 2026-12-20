/********************************************************************************
* Tokens.KeywordValue.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Base type for keyword tokens that capture a raw value from their source line.
    /// </summary>
    internal abstract record KeywordValueToken<TValue> : ValueToken<TValue>
    {
        protected static bool ValidateKeywordValue(LexerState state, string keyword, string value, int valueStart)
        {
            if (value.Length is not 0)
                return true;

            SourceReader source = state.Source;
            state.Diagnostics.AddLexerError
            (
                DiagnosticCode.MissingKeywordValue,
                string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, keyword),
                source.GetLocation(valueStart),
                source.Document
            );
            return false;
        }

        protected static bool TryReadKeywordValue(SourceReader source, string keyword, out string value, out int tokenEnd)
            => TryReadKeywordValue(source, keyword, out value, out _, out tokenEnd);

        protected static bool TryReadKeywordValue(SourceReader source, string keyword, out string value, out int valueStart, out int tokenEnd)
        {
            value = string.Empty;
            valueStart = 0;
            tokenEnd = 0;

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return false;

            if (c_inlineWhitespaceCharacters.AsSpan().IndexOf((char) source.Peek(keyword.Length)) < 0)
            {
                if (source.IsEndOfLine(keyword.Length))
                {
                    valueStart = tokenEnd = keyword.Length;
                    return true;
                }

                return false;
            }

            int rawValueStart = keyword.Length + source.Skip(keyword.Length, c_inlineWhitespaceCharacters);

            ReadOnlySpan<char> rawValue = source.ReadUntil(rawValueStart, c_lineBreakCharacters);

            value = rawValue.Trim().ToString();
            valueStart = rawValueStart + rawValue.Length - rawValue.TrimStart().Length;
            tokenEnd = rawValueStart + rawValue.Length;

            return true;
        }
    }

    internal abstract record KeywordValueToken : KeywordValueToken<string>;
}
