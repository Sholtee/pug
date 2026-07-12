/********************************************************************************
* Tokens.StartAttributes.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>start-attributes</c> token that opens a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record StartAttributesToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '(')
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new StartAttributesToken
                {
                    Start = source.Location,
                    End = source.Consume(1)
                }
            );
        }
    }
}
