/********************************************************************************
* Tokens.EndTagInterpolation.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>]</c> token that closes an inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal sealed record EndTagInterpolationToken : Token
    {
        public static bool TryTokenize(LexerState state, out EndTagInterpolationToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not ']')
                return false;

            token = new EndTagInterpolationToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(1)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output) => output.Write("]");
    }
}
