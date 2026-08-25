/********************************************************************************
* Tokens.StartText.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Consumes the leading separator that starts inline text after a statement without producing a real token.
    /// </summary>
    /// <example><code><![CDATA[p Inline text]]></code></example>
    internal sealed record StartTextToken : Token
    {
        public static bool TryTokenize(LexerState state, out StartTextToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not ' ')
                return false;

            token = new StartTextToken
            {
                Document = source.Document,
                Start = source.Location,
                End = source.Consume(1)
            };

            return true;
        }

        public override void WriteTo(ITextOutput output) => output.Write(" ");
    }
}
