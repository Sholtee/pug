/********************************************************************************
* Tokens.EndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>end-attributes</c> token that closes a parenthesized attribute list.
    /// </summary>
    /// <example><code><![CDATA[a(href="//google.com") Google]]></code></example>
    internal sealed record EndAttributesToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
