/********************************************************************************
* Tokens.Pipe.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>pipe</c> token that starts a pipe-prefixed text line.
    /// </summary>
    /// <example><code><![CDATA[| Plain text]]></code></example>
    internal sealed record PipeToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state, out PipeToken token)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '|')
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            token = new PipeToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(1)
                )
            };

            if (c_inlineWhitespaceCharacters.IndexOf((char) source.Peek(0)) >= 0)
                source.Consume(1);

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("| ");
        }
    }
}
