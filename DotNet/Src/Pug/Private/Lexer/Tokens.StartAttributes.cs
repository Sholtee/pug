/********************************************************************************
* Tokens.StartAttributes.cs                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>start-attributes</c> token that opens a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record StartAttributesToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state, out StartAttributesToken token)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '(')
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            token = new StartAttributesToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(1)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
            => output.Write("(");
    }
}
