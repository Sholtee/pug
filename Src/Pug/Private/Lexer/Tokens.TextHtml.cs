/********************************************************************************
* Tokens.TextHtml.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>text-html</c> token for a raw HTML-looking text line.
    /// </summary>
    /// <example><code><![CDATA[<strong>Raw HTML</strong>]]></code></example>
    internal sealed record TextHtmlToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
