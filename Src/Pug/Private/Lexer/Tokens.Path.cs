/********************************************************************************
* Tokens.Path.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>path</c> token containing the path that follows <c>extends</c> or <c>include</c>.
    /// </summary>
    /// <example><code><![CDATA[include includes/nav.pug]]></code></example>
    internal sealed record PathToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
