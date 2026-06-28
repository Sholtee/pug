/********************************************************************************
* Tokens.Else.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>else</c> token in a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[else]]></code></example>
    internal sealed record ElseToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
