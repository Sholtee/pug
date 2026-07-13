/********************************************************************************
* Tokens.Dot.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>dot</c> token that starts a pipeless text block after a tag.
    /// </summary>
    /// <example><code><![CDATA[script.\n  console.log('ready')]]></code></example>
    internal sealed record DotToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '.')
                return TokenizationFailure.Instance;

            int tokenEnd = source.Skip(1, " \t") + 1;

            if (source.GetLineBreakLength(tokenEnd) is 0)
                return TokenizationFailure.Instance;

            state.ModeState = new PipelessTextContext();

            return new TokenizationSuccess
            (
                new DotToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
