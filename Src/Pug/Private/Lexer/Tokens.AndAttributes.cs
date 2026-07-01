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
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;
            const string Attributes = "&attributes(";

            if (!source.Read(0, Attributes.Length).Equals(Attributes.AsSpan(), StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            if (!ExpressionReader.TryReadEnclosed(source, Attributes.Length - 1, '(', out ReadOnlySpan<char> value, out int tokenEnd))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new AndAttributesToken
                {
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Commit(tokenEnd),
                }
            );
        }
    }
}
