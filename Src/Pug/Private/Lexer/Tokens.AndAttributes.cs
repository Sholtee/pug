/********************************************************************************
* Tokens.AndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>&amp;attributes</c> token that expands an object into element attributes.
    /// </summary>
    /// <example><code><![CDATA[div#foo(attr-1="foo")&attributes(new Dictionary<string, object?> { ["attr-2"] = "bar" })]]></code></example>
    internal sealed record AndAttributesToken : ValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            const string Attributes = "&attributes(";

            token = null;

            if (!source.Read(0, Attributes.Length).Equals(Attributes.AsSpan(), StringComparison.Ordinal))
                return false;

            if (!ExpressionReader.TryReadEnclosed(source, Attributes.Length - 1, '(', out int tokenEnd))
                return false;

            token = new AndAttributesToken
            {
                Start = source.Location,
                Value = source.Read(Attributes.Length, tokenEnd - Attributes.Length - 1).ToString(),
                End = source.Commit(tokenEnd),
            };

            return true;
        }
    }
}
