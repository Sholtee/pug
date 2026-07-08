/********************************************************************************
* Tokens.DynamicTag.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>interpolation</c> token for a dynamic tag expression.
    /// </summary>
    /// <example><code><![CDATA[#{tagName} Dynamic tag]]></code></example>
    internal sealed record DynamicTagToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '#' || source.Peek(1) is not '{' || !TryReadEnclosedExpression(source, 1, out ReadOnlySpan<char> value, out int tokenEnd) || value.IsEmpty)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new DynamicTagToken
                {
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
