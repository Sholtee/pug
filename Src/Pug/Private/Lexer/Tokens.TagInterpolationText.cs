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
        public static bool TryTokenize(LexerState state, out TagInterpolationTextToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            // Recognize "#[" as a token start so it is not consumed as interpolation text.
            // This mode does not handle that token, causing nested tag interpolation to be rejected.
            if (!TryReadText(source, ']', out string value, out int textEnd))
                return false;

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

            return true;
        }
    }
}
