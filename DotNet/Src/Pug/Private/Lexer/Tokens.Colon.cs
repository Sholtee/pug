/********************************************************************************
* Tokens.Colon.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>:</c> token used by inline block expansion or interpolated element nesting.
    /// </summary>
    /// <example><code><![CDATA[p: strong Name]]></code></example>
    internal sealed record ColonToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state, out ColonToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) != ':')
                return TokenizationResult.NoMatch;

            int spaces = source.Skip(1, " ");
            if (spaces is 0)
                return TokenizationResult.NoMatch;

            token = new ColonToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(spaces + 1)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output) => output.Write(": ");
    }
}
