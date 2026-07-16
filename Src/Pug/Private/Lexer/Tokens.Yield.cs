/********************************************************************************
* Tokens.Yield.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>yield</c> token for yielding a template block.
    /// </summary>
    /// <example><code><![CDATA[yield]]></code></example>
    internal sealed record YieldToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens) =>
            TryTokenizePlaceholder(state.Source, tokens);
    }
}
