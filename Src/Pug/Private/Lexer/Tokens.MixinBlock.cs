/********************************************************************************
* Tokens.MixinBlock.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>mixin-block</c> token for yielding caller content inside a mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin wrapper\n  block]]></code></example>
    internal sealed record MixinBlockToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens) =>
            TryTokenizePlaceholder(state.Source, tokens);
    }
}
