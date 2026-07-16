/********************************************************************************
* Tokens.Default.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>default</c> token in a case block.
    /// </summary>
    /// <example><code><![CDATA[default]]></code></example>
    internal sealed record DefaultToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            const string keyword = "default";

            if (!source.Read(0, keyword.Length).Equals(keyword, StringComparison.Ordinal))
                return false;

            int tokenEnd = keyword.Length + source.Skip(keyword.Length, " \t");
            if (!source.IsEndOfLine(tokenEnd))
                return false;

            tokens.Add
            (
                new DefaultToken
                {
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
