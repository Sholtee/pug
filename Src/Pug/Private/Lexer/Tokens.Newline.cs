/********************************************************************************
* Tokens.Newline.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>newline</c> token separating sibling Pug statements.
    /// </summary>
    /// <example><code><![CDATA[p First\np Second]]></code></example>
    internal sealed record NewlineToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
