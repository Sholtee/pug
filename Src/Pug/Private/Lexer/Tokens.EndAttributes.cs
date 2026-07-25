/********************************************************************************
* Tokens.EndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>end-attributes</c> token that closes a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record EndAttributesToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;
            int leadingWhitespace = source.Skip(0, c_inlineWhitespaceCharacters + c_lineBreakCharacters);

            if (source.Peek(leadingWhitespace) is not ')')
                return false;

            SourceLocation start = source.Consume(leadingWhitespace);

            tokens.Add
            (
                new EndAttributesToken
                {
                    Start = start,
                    End = source.Consume(1)
                }
            );

            return true;
        }
    }
}
