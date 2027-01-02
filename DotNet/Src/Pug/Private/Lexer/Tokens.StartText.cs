/********************************************************************************
* Tokens.StartText.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Consumes the leading separator that starts inline text after a statement without producing a real token.
    /// </summary>
    /// <example><code><![CDATA[p Inline text]]></code></example>
    internal sealed record StartTextToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state, out StartTextToken token)
        {
            SourceReader source = state.Source;

            if (c_inlineWhitespaceCharacters.IndexOf((char) source.Peek(0)) < 0)
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            token = new StartTextToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(1)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output) => output.Write(" ");
    }
}
