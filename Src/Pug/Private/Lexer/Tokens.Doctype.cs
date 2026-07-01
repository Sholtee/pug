/********************************************************************************
* Tokens.Doctype.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>doctype</c> token.
    /// </summary>
    /// <example><code><![CDATA[doctype html]]></code></example>
    internal sealed record DoctypeToken : ValueToken<string>
    {
        public static TokenizationResult TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
