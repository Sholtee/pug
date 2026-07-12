/********************************************************************************
* Tokens.While.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>while</c> token for a C# while loop.
    /// </summary>
    /// <example><code><![CDATA[while n < 5]]></code></example>
    internal sealed record WhileToken : KeywordValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordExpression(source, "while", out string value, out int tokenEnd))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new WhileToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
