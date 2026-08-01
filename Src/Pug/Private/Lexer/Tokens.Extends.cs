/********************************************************************************
* Tokens.Extends.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>extends</c> token for template inheritance.
    /// </summary>
    /// <example><code><![CDATA[extends layout.pug]]></code></example>
    internal sealed record ExtendsToken : KeywordValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, "extends", out string value, out int tokenEnd) || value.Length is 0)
                return false;

            tokens.Add
            (
                new ExtendsToken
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
