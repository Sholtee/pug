/********************************************************************************
* Tokens.Yield.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>yield</c> token for yielding a template block.
    /// </summary>
    /// <example><code><![CDATA[yield]]></code></example>
    internal sealed record YieldToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            const string keyword = "yield";

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return false;

            int tokenEnd = keyword.Length + source.Skip(keyword.Length, " \t");
            if (!source.IsEndOfLine(tokenEnd))
                return false;

            tokens.Add
            (
                new YieldToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
