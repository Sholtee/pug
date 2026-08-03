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

            tokens.Add
            (
                new SlashToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(source.Skip(1, c_inlineWhitespaceCharacters) + 1)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer) => writer.WriteInline("/");
    }
}
