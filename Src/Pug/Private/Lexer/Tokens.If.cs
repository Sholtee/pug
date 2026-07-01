/********************************************************************************
* Tokens.If.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>if</c> token for a conditional expression.
    /// </summary>
    /// <example><code><![CDATA[if user.IsAdmin]]></code></example>
    internal sealed record IfToken : ValueToken<string>
    {
        public static TokenizationResult TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
