/********************************************************************************
* Tokens.Include.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>include</c> token for including another Pug file.
    /// </summary>
    /// <example><code><![CDATA[include includes/head.pug]]></code></example>
    internal sealed record IncludeToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
