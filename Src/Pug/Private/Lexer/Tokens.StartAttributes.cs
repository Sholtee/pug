/********************************************************************************
* Tokens.StartAttributes.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>start-attributes</c> token that opens a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record StartAttributesToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '(')
                return false;

            tokens.Add
            (
                new StartAttributesToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(1)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
            => writer.WriteInline("(");
    }
}
