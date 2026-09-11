/********************************************************************************
* Tokens.Slash.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>slash</c> token used for explicit self-closing tags.
    /// </summary>
    /// <example><code><![CDATA[br/]]></code></example>
    internal sealed record SlashToken : Token
    {
        public static bool TryTokenize(LexerState state, out SlashToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '/')
                return false;

            token = new SlashToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(source.Skip(1, c_inlineWhitespaceCharacters) + 1)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output) => output.Write("/");
    }
}
