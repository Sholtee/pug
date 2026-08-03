/********************************************************************************
* Tokens.StartText.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Consumes the leading separator that starts inline text after a statement without producing a real token.
    /// </summary>
    /// <example><code><![CDATA[p Inline text]]></code></example>
    internal sealed record StartTextToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not ' ')
                return false;

            tokens.Add
            (
                new StartTextToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(1)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer) => writer.WriteInline(" ");
    }
}
