/********************************************************************************
* Tokens.Pipe.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>pipe</c> token that starts a pipe-prefixed text line.
    /// </summary>
    /// <example><code><![CDATA[| Plain text]]></code></example>
    internal sealed record PipeToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '|')
                return TokenizationFailure.Instance;

            PipeToken token = new()
            {
                Start = source.Location,
                End = source.Consume(1)
            };

            if (source.Peek(0) is ' ')
                source.Consume(1);

            return new TokenizationSuccess(token);
        }
    }
}
