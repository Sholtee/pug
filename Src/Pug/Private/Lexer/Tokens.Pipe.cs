/********************************************************************************
* Tokens.Pipe.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>pipe</c> token that starts a pipe-prefixed text line.
    /// </summary>
    /// <example><code><![CDATA[| Plain text]]></code></example>
    internal sealed record PipeToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '|')
                return false;

            tokens.Add
            (
                new PipeToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(1)
                }
            );

            if (source.Peek(0) is ' ')
                source.Consume(1);

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline("| ");
        }
    }
}
