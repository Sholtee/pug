/********************************************************************************
* Tokens.Slash.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>slash</c> token used for explicit self-closing tags.
    /// </summary>
    /// <example><code><![CDATA[br/]]></code></example>
    internal sealed record SlashToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state, out SlashToken token)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '/')
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            token = new SlashToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(source.Skip(1, c_inlineWhitespaceCharacters) + 1)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output) => output.Write("/");
    }
}
