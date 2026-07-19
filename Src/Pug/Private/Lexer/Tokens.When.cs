/********************************************************************************
* Tokens.When.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>when</c> token inside a case block.
    /// </summary>
    /// <example><code><![CDATA[when "admin"]]></code></example>
    internal sealed record WhenToken : KeywordExpressionToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordExpression(source, "when", out string value, out int tokenEnd))
                return false;

            tokens.Add
            (
                new WhenToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
