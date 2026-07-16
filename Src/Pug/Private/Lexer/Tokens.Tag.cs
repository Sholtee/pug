/********************************************************************************
* Tokens.Tag.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>tag</c> token for an element name.
    /// </summary>
    /// <example><code><![CDATA[p Hello]]></code></example>
    internal sealed record TagToken : ValueToken
    {
        private const string TagNameCharacters = NameCharacters + ":";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            int tokenEnd = source.Skip(0, WordCharacters);
            if (tokenEnd is 0)
                return false;

            tokenEnd += source.Skip(tokenEnd, TagNameCharacters);

            while (source.Peek(tokenEnd - 1) is '-' or ':')
                tokenEnd--;

            tokens.Add
            (
                new TagToken
                {
                    Start = source.Location,
                    Value = source.Read(0, tokenEnd).ToString(),
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
