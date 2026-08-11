/********************************************************************************
* Tokens.EndTagInterpolation.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>]</c> token that closes an inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal sealed record EndTagInterpolationToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not ']')
                return false;

            tokens.Add
            (
                new EndTagInterpolationToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(1)
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output) => output.Write("]");
    }
}
