/********************************************************************************
* Tokens.MixinBlock.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>mixin-block</c> token for yielding caller content inside a mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin wrapper\n  block]]></code></example>
    internal sealed record MixinBlockToken : Token
    {
        private const string c_keyword = "block";

        public static bool TryTokenize(LexerState state, out MixinBlockToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal))
                return false;

            int tokenEnd = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (!source.IsEndOfLine(tokenEnd))
                return false;

            token = new MixinBlockToken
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
