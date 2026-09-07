/********************************************************************************
* Tokens.Default.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>default</c> token in a case block.
    /// </summary>
    /// <example><code><![CDATA[default]]></code></example>
    internal sealed record DefaultToken : Token
    {
        private const string c_keyword = "default";

        public static bool TryTokenize(LexerState state, out DefaultToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal))
                return false;

            int tokenEnd = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (!source.IsEndOfLine(tokenEnd) && source.Peek(tokenEnd) is not ':')
                return false;

            token = new DefaultToken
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
