/********************************************************************************
* Tokens.Doctype.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>doctype</c> token.
    /// </summary>
    /// <example><code><![CDATA[doctype html]]></code></example>
    internal sealed record DoctypeToken : KeywordValueToken<string>
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, "doctype", out string value, out int tokenEnd))
                return false;

            tokens.Add
            (
                new DoctypeToken
                {
                    Start = source.Location,
                    Value = value,  // empty values are allowed
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
