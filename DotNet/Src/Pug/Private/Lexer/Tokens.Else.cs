/********************************************************************************
* Tokens.Else.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>else</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else]]></code></example>
    internal sealed record ElseToken : Token
    {
        private const string c_keyword = "else";

        public static TokenizationResult TryTokenize(LexerState state, out ElseToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            int tokenEnd = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (!source.IsEndOfLine(tokenEnd) && !ColonToken.StartsAt(source, tokenEnd))
                return TokenizationResult.NoMatch;

            token = new ElseToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output) => output.Write(c_keyword);
    }
}
