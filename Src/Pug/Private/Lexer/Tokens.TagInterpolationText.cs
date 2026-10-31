/********************************************************************************
* Tokens.TagInterpolationText.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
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
            TokenizationResult result = TryReadText(state, ']', out string value, out int textEnd);
            if (result is not TokenizationResult.Matched)
            {
                token = null!;
                return result;
            }

            token = new TagInterpolationTextToken
            {
                Value = value,
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(textEnd)
                )
            };

            return TokenizationResult.Matched;
        }
    }
}
