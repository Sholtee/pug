/********************************************************************************
* Tokens.When.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>when</c> token inside a case block.
    /// </summary>
    /// <example><code><![CDATA[when "admin"]]></code></example>
    internal sealed record WhenToken : KeywordValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordExpression(source, "when", out string value, out int tokenEnd))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new WhenToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
