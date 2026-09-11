/********************************************************************************
* Tokens.Pipe.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>pipe</c> token that starts a pipe-prefixed text line.
    /// </summary>
    /// <example><code><![CDATA[| Plain text]]></code></example>
    internal sealed record PipeToken : Token
    {
        public static bool TryTokenize(LexerState state, out PipeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '|')
                return false;

            token = new PipeToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(1)
                )
            };

            if (source.Peek(0) is ' ')
                source.Consume(1);

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("| ");
        }
    }
}
