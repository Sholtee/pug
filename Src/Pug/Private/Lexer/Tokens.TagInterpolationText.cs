/********************************************************************************
* Tokens.TagInterpolationText.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents plain text that recognizes expression and inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal sealed record TagInterpolationTextToken : TextToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadText(source, allowTagInterpolation: true, terminator: null, out string value, out int textEnd))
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

        public override void WriteTo(ITextOutput output) => output.Write(EscapeTokenStarts(Value, allowTagInterpolation: true));
    }
}
