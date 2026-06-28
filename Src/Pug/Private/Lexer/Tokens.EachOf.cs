/********************************************************************************
* Tokens.EachOf.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>eachOf</c> token for iterating over a C# expression with <c>of</c>.
    /// </summary>
    /// <example><code><![CDATA[each item of items]]></code></example>
    internal sealed record EachOfToken : IterationToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
