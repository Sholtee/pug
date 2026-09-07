/********************************************************************************
* Tokens.EndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>end-attributes</c> token that closes a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record EndAttributesToken : Token
    {
        public static bool TryTokenize(LexerState state, out EndAttributesToken token)
        {
            token = null!;
            SourceReader source = state.Source;
            int leadingWhitespace = source.Skip(0, c_whitespaceCharacters);

            if (source.Peek(leadingWhitespace) is not ')')
                return false;

            token = new EndAttributesToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Consume(leadingWhitespace),
                    source.Consume(1)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
            => output.Write(")");
    }
}
