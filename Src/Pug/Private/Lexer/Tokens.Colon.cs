/********************************************************************************
* Tokens.Colon.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>:</c> token used by inline tag nesting.
    /// </summary>
    /// <example><code><![CDATA[p: strong Name]]></code></example>
    internal sealed record ColonToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) != ':')
                return TokenizationFailure.Instance;

            int spaces = source.Skip(1, " ");

            if (spaces is 0)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new ColonToken
                {
                    Start = source.Location,
                    End = source.Consume(1 + spaces)
                }
            );
        }
    }
}
