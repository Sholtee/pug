/********************************************************************************
* Tokens.Mixin.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>mixin</c> token for declaring a reusable Pug mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin list(string[] items)]]></code></example>
    internal sealed record MixinToken : ArgumentsToken
    {
        public static TokenizationResult TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
