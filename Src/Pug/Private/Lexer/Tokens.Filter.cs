/********************************************************************************
* Tokens.Filter.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>filter</c> token for a named text filter.
    /// </summary>
    /// <example><code><![CDATA[:markdown]]></code></example>
    internal sealed record FilterToken : ValueToken
    {
        public static TokenizationSuccess? TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
