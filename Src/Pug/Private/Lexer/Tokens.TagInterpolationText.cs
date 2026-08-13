/********************************************************************************
* Tokens.TagInterpolationText.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents plain text inside an inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[#[strong important #{name}]]]></code></example>
    internal sealed record TagInterpolationTextToken : TextToken
    {
        public new static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            // Recognize "#[" as a token start so it is not consumed as interpolation text.
            // This mode does not handle that token, causing nested tag interpolation to be rejected.
            if (!TryReadText(source, ']', out string value, out int textEnd))
                return false;

            tokens.Add
            (
                new TagInterpolationTextToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(textEnd)
                }
            );

            return true;
        }
    }
}
