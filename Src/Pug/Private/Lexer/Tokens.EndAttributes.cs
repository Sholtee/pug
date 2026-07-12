/********************************************************************************
* Tokens.EndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>end-attributes</c> token that closes a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record EndAttributesToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;
            int leadingWhitespace = source.Skip(0, " \t\r\n");

            if (source.Peek(leadingWhitespace) is not ')')
                return TokenizationFailure.Instance;

            Location start = source.Consume(leadingWhitespace);

            return new TokenizationSuccess
            (
                new EndAttributesToken
                {
                    Start = start,
                    End = source.Consume(1)
                }
            );
        }
    }
}
