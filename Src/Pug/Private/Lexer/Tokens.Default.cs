/********************************************************************************
* Tokens.Default.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>default</c> token in a case block.
    /// </summary>
    /// <example><code><![CDATA[default]]></code></example>
    internal sealed record DefaultToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
