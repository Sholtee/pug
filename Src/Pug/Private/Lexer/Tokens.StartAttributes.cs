/********************************************************************************
* Tokens.StartAttributes.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>start-attributes</c> token that opens a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record StartAttributesToken : Token
    {
        public static bool TryTokenize(LexerState state, out StartAttributesToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '(')
                return false;

            token = new StartAttributesToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(1)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
            => output.Write("(");
    }
}
