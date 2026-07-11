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
    internal sealed record AndAttributesToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;
            const string Attributes = "&attributes(";

            if (!source.Read(0, Attributes.Length).Equals(Attributes, StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new AndAttributesToken
                {
                    Start = source.Location,
                    Value = ReadEnclosedExpression(source, Attributes.Length - 1, out int tokenEnd).ToString(),
                    End = source.Consume(tokenEnd),
                }
            );
        }
    }
}
