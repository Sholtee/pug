/********************************************************************************
* Tokens.If.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents an <c>if</c> token for an <c>if</c> or <c>unless</c> conditional expression.
    /// </summary>
    /// <example><code><![CDATA[if user.IsAdmin]]></code></example>
    internal sealed record IfToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (TryReadKeyword("if", out int expressionStart))
                return CreateToken(expressionStart, negate: false);

            if (TryReadKeyword("unless", out expressionStart))
                return CreateToken(expressionStart, negate: true);

            return TokenizationFailure.Instance;

            bool TryReadKeyword(string keyword, out int expressionStart)
            {
                ReadOnlySpan<char> value = source.ReadUntil(0, " \t(\r\n");

                if (!value.Equals(keyword, StringComparison.Ordinal))
                {
                    expressionStart = 0;
                    return false;
                }

                expressionStart = value.Length;
                expressionStart += source.Skip(expressionStart, " \t");
                return true;
            }

            TokenizationResult CreateToken(int expressionStart, bool negate)
            {
                string value = ReadExpression(source, expressionStart, "\r\n", out int tokenEnd).ToString().Trim();
                if (value.Length is 0)
                    throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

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
