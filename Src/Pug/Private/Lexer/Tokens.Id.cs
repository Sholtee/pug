/********************************************************************************
* Tokens.Id.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>id</c> token emitted by id shorthand.
    /// </summary>
    /// <example><code><![CDATA[a#main-link]]></code></example>
    internal sealed record IdToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
