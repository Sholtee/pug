/********************************************************************************
* Tokens.Slash.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>slash</c> token used for explicit self-closing tags.
    /// </summary>
    /// <example><code><![CDATA[br/]]></code></example>
    internal sealed record SlashToken : Token
    {
        public static TokenizationSuccess? TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '/')
                return null;

            int tokenEnd = source.Skip(1, " \t") + 1;

            return new TokenizationSuccess
            (
                new SlashToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
