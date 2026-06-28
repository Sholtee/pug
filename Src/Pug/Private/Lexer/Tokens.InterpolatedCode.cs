/********************************************************************************
* Tokens.InterpolatedCode.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>interpolated-code</c> token inside text interpolation.
    /// </summary>
    /// <example><code><![CDATA[p Hello #{name}]]></code></example>
    internal sealed record InterpolatedCodeToken : RenderedValueTokenEx<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
