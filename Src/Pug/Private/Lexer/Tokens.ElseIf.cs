/********************************************************************************
* Tokens.ElseIf.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>else-if</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else if isGuest]]></code></example>
    internal sealed record ElseIfToken : ValueToken<string>
    {
        public static TokenizationResult TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
