/********************************************************************************
* Tokens.Eos.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>eos</c> token emitted at the end of the source.
    /// </summary>
    /// <example><code><![CDATA[p Done]]></code></example>
    internal sealed record EosToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
