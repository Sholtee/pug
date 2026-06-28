/********************************************************************************
* Tokens.Class.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>class</c> token emitted by dot class shorthand.
    /// </summary>
    /// <example><code><![CDATA[a.button]]></code></example>
    internal sealed record ClassToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
