/********************************************************************************
* Tokens.Dot.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>dot</c> token that starts a pipeless text block after a tag.
    /// </summary>
    /// <example><code><![CDATA[script.\n  console.log('ready')]]></code></example>
    internal sealed record DotToken : Token
    {
        public static bool TryTokenize(LexerState state, out DotToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '.')
                return false;

            int tokenEnd = source.Skip(1, c_inlineWhitespaceCharacters) + 1;

            if (source.GetLineBreakLength(tokenEnd) is 0)
                return false;

            token = new DotToken
            {
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(".");
        }
    }
}
