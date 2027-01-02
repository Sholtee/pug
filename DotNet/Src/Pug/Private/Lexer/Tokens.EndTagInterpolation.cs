/********************************************************************************
* Tokens.EndTagInterpolation.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>]</c> token that closes an inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal sealed record EndTagInterpolationToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state, out EndTagInterpolationToken token)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not ']')
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            token = new EndTagInterpolationToken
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

        public override void WriteTo(ITextOutput output) => output.Write("]");
    }
}
