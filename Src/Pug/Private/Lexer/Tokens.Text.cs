/********************************************************************************
* Tokens.Text.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>text</c> token for plain text content.
    /// </summary>
    /// <example><code><![CDATA[| Plain text]]></code></example>
    internal sealed record TextToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
