/********************************************************************************
* Tokens.StartText.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Consumes the leading separator that starts inline text after a statement without producing a real token.
    /// </summary>
    /// <example><code><![CDATA[p Inline text]]></code></example>
    internal sealed record StartTextToken : Token
    {
        public static TokenizationSuccess? TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not ' ')
                return null;

            source.Consume(1);
            return TokenizationSuccess.Empty;
        }
    }
}
