/********************************************************************************
* Tokens.Colon.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>:</c> token used by inline block expansion or interpolated element nesting.
    /// </summary>
    /// <example><code><![CDATA[p: strong Name]]></code></example>
    internal sealed record ColonToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) != ':')
                return false;

            int spaces = source.Skip(1, " ");

            if (spaces is 0)
                return false;

            tokens.Add
            (
                new ColonToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(1 + spaces)
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output) => output.Write(": ");
    }
}
