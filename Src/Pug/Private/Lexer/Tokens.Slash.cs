/********************************************************************************
* Tokens.Slash.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>slash</c> token used for explicit self-closing tags.
    /// </summary>
    /// <example><code><![CDATA[br/]]></code></example>
    internal sealed record SlashToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '/')
                return false;

            int tokenEnd = source.Skip(1, c_inlineWhitespaceCharacters) + 1;

            tokens.Add
            (
                new SlashToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
