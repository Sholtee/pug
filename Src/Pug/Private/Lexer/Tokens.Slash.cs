/********************************************************************************
* Tokens.Slash.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>slash</c> token used for explicit self-closing tags.
    /// </summary>
    /// <example><code><![CDATA[br/]]></code></example>
    internal sealed record SlashToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
