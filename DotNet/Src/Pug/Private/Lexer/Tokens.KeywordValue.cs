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
        protected readonly record struct KeywordValue(string Text, int ValueStart, int TokenEnd);

        protected static bool ValidateKeywordValue(LexerState state, string keyword, KeywordValue value)
        {
            if (value.Text.Length is not 0)
                return true;

            SourceReader source = state.Source;
            state.Diagnostics.AddLexerError
            (
                DiagnosticCode.MissingKeywordValue,
                string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, keyword),
                source.GetLocation(value.ValueStart),
                source.Document
            );
            return false;
        }

        protected static bool TryReadKeywordValue(SourceReader source, string keyword, out KeywordValue value)
        {
            value = default;

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return false;

            if
            (
                c_inlineWhitespaceCharacters.IndexOf((char) source.Peek(keyword.Length)) < 0 &&
                !source.IsEndOfLine(keyword.Length)
            )
                return false;

            ReadOnlySpan<char>
                rawValue = source.ReadUntil(keyword.Length, c_lineBreakCharacters),
                text = rawValue.TrimStart();
            int tokenEnd = keyword.Length + rawValue.Length;

            value = new KeywordValue
            (
                text
                    .TrimEnd()
                    .ToString(),
                tokenEnd - text.Length,
                tokenEnd
            );
            return true;
        }
    }

    internal abstract record KeywordValueToken : KeywordValueToken<string>;
}
