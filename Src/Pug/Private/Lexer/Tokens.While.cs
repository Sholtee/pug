/********************************************************************************
* Tokens.While.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>while</c> token for a C# while loop.
    /// </summary>
    /// <example><code><![CDATA[while n < 5]]></code></example>
    internal sealed record WhileToken : ValueToken<string>
    {
        public static TokenizationResult TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
