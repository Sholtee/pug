/********************************************************************************
* Tokens.BlockCode.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>blockcode</c> token that starts an indented block of unbuffered C# code.
    /// </summary>
    /// <example><code><![CDATA[-\n  const string title = "Pug"]]></code></example>
    internal sealed record BlockCodeToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) != '-')
                return TokenizationFailure.Instance;

            int trailingWhitespace = source.Skip(1, " \t");

            if (source.Peek(1 + trailingWhitespace) is not (-1 or '\r' or '\n'))
                return TokenizationFailure.Instance;

            BlockCodeToken token = new()
            {
                Start = source.Location,
                End = source.Consume(1)
            };

            source.Consume(trailingWhitespace);

            return new TokenizationSuccess(token);
        }
    }
}
