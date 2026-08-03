/********************************************************************************
* Tokens.EndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>end-attributes</c> token that closes a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record EndAttributesToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;
            int leadingWhitespace = source.Skip(0, c_whitespaceCharacters);

            if (source.Peek(leadingWhitespace) is not ')')
                return false;

            tokens.Add
            (
                new EndAttributesToken
                {
                    Document = source.Document,
                    Start = source.Consume(leadingWhitespace),
                    End = source.Consume(1)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
            => writer.WriteInline(")");
    }
}
