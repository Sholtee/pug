/********************************************************************************
* Tokens.Tag.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>tag</c> token for an element name.
    /// </summary>
    /// <example><code><![CDATA[p Hello]]></code></example>
    internal sealed record TagToken : ValueToken<string>
    {
        public static TokenizationResult TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
