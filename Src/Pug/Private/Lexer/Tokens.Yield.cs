/********************************************************************************
* Tokens.Yield.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>yield</c> token for yielding a template block.
    /// </summary>
    /// <example><code><![CDATA[yield]]></code></example>
    internal sealed record YieldToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
