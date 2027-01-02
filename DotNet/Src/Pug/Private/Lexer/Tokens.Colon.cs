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
        /// <summary>
        /// Checks whether a colon at <paramref name="offset"/> is followed by a space or tab without consuming input.
        /// </summary>
        public static bool StartsAt(SourceReader source, int offset)
            => source.Peek(offset) is ':' && source.Peek(offset + 1) is ' ' or '\t';

        public static TokenizationResult TryTokenize(LexerState state, out ColonToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!StartsAt(source, 0))
                return TokenizationResult.NoMatch;

            int tokenEnd = 2 + source.Skip(2, c_inlineWhitespaceCharacters);

            token = new ColonToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output) => output.Write(": ");
    }
}
