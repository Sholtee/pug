/********************************************************************************
* Tokens.Include.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>include</c> token for including another Pug file.
    /// </summary>
    /// <example><code><![CDATA[include includes/head.pug]]></code></example>
    internal sealed record IncludeToken : KeywordValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, "include", out string value, out int tokenEnd) || value.Length is 0)
                return false;

            tokens.Add
            (
                new IncludeToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
