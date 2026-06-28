/********************************************************************************
* Tokens.EndPipelessText.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>end-pipeless-text</c> token that closes an indented pipeless text region.
    /// </summary>
    /// <example><code><![CDATA[style.\n  body { color: red; }]]></code></example>
    internal sealed record EndPipelessTextToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
