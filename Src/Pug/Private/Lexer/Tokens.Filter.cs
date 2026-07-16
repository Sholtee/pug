/********************************************************************************
* Tokens.Filter.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>filter</c> token for a named text filter.
    /// </summary>
    /// <example><code><![CDATA[:markdown]]></code></example>
    internal sealed record FilterToken : ValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens) =>
            TryTokenizePlaceholder(state.Source, tokens);
    }
}
