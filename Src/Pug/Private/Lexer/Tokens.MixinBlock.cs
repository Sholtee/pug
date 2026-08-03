/********************************************************************************
* Tokens.MixinBlock.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>mixin-block</c> token for yielding caller content inside a mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin wrapper\n  block]]></code></example>
    internal sealed record MixinBlockToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            const string c_keyword = "block";

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal))
                return false;

            int tokenEnd = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (!source.IsEndOfLine(tokenEnd))
                return false;

            tokens.Add
            (
                new MixinBlockToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer) => writer.WriteInline("block");
    }
}
