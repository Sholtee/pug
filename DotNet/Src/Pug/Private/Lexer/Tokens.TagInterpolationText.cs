/********************************************************************************
* Tokens.TagInterpolationText.cs                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents plain text inside an inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[#[strong important #{name}]]]></code></example>
    internal sealed record TagInterpolationTextToken : TextToken
    {
        public static TokenizationResult TryTokenize(LexerState state, out TagInterpolationTextToken token)
        {
            SourceReader source = state.Source;

            // Recognize "#[" as a token start so it is not consumed as interpolation text.
            // This mode does not handle that token, causing nested tag interpolation to be rejected.
            TokenizationResult result = TryReadText(state, ']', out TextSegment text);
            if (result is not TokenizationResult.Matched)
            {
                token = null!;
                return result;
            }

            token = new TagInterpolationTextToken
            {
                Value = text.Value,
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(text.TokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }
    }
}
