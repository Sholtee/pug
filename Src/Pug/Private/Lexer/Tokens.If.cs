/********************************************************************************
* Tokens.If.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>if</c> token for an <c>if</c> or <c>unless</c> conditional expression.
    /// </summary>
    /// <example><code><![CDATA[if user.IsAdmin]]></code></example>
    internal sealed record IfToken : KeywordExpressionToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (TryReadKeywordExpression(source, "if", out string value, out int tokenEnd))
            {
                tokens.Add(CreateToken(value, tokenEnd, negate: false));
                return true;
            }

            if (TryReadKeywordExpression(source, "unless", out value, out tokenEnd))
            {
                tokens.Add(CreateToken(value, tokenEnd, negate: true));
                return true;
            }

            return false;

            IfToken CreateToken(string value, int tokenEnd, bool negate)
            {
                return new IfToken
                {
                    Start = source.Location,
                    Value = negate ? $"!({value})" : value,
                    End = source.Consume(tokenEnd)
                };
            }
        }
    }
}
