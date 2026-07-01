/********************************************************************************
* Tokens.StartPipelessText.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>start-pipeless-text</c> token that opens an indented pipeless text region.
    /// </summary>
    /// <example><code><![CDATA[script.\n  console.log('ready')]]></code></example>
    internal sealed record StartPipelessTextToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state) =>
            TryTokenizePlaceholder(state.Source);
    }
}
