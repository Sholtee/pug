/********************************************************************************
* Tokens.Outdent.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>outdent</c> token emitted when a nested block ends.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One\np Outside]]></code></example>
    internal sealed record OutdentToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
