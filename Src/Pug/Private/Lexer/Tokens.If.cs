/********************************************************************************
* Tokens.If.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>if</c> token for an <c>if</c> or <c>unless</c> conditional expression.
    /// </summary>
    /// <example><code><![CDATA[if user.IsAdmin]]></code></example>
    internal sealed record IfToken : KeywordValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (TryReadKeywordExpression(source, "if", out string value, out int tokenEnd))
                return CreateToken(value, tokenEnd, negate: false);

            if (TryReadKeywordExpression(source, "unless", out value, out tokenEnd))
                return CreateToken(value, tokenEnd, negate: true);

            return TokenizationFailure.Instance;

            TokenizationResult CreateToken(string value, int tokenEnd, bool negate)
            {
                return new TokenizationSuccess
                (
                    new IfToken
                    {
                        Start = source.Location,
                        Value = negate ? $"!({value})" : value,
                        End = source.Consume(tokenEnd)
                    }
                );
            }
        }
    }
}
