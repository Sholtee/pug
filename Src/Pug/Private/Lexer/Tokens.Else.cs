/********************************************************************************
* Tokens.Else.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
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

        public static bool TryTokenize(LexerState state, out ElseToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal))
                return false;

            int tokenEnd = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (!source.IsEndOfLine(tokenEnd) && source.Peek(tokenEnd) is not ':')
                return false;

            token = new ElseToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output) => output.Write(c_keyword);
    }
}
