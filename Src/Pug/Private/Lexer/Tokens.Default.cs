/********************************************************************************
* Tokens.Default.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>default</c> token in a case block.
    /// </summary>
    /// <example><code><![CDATA[default]]></code></example>
    internal sealed record DefaultToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            const string keyword = "default";

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            int tokenEnd = keyword.Length + source.Skip(keyword.Length, " \t");
            if (!source.IsEndOfLine(tokenEnd))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new DefaultToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
