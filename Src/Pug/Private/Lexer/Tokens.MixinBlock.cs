/********************************************************************************
* Tokens.MixinBlock.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>mixin-block</c> token for yielding caller content inside a mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin wrapper\n  block]]></code></example>
    internal sealed record MixinBlockToken : Token
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
