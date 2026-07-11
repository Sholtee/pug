/********************************************************************************
* Tokens.RenderedExpression.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a rendered expression token for buffered C# output.
    /// </summary>
    /// <example><code><![CDATA[= pageTitle]]></code></example>
    internal sealed record RenderedExpressionToken : RenderedValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            int valueStart;
            bool mustEscape;

            switch (source.Peek(0))
            {
                case '=':
                    valueStart = 1;
                    mustEscape = true;
                    break;

                case '!' when source.Peek(1) == '=':
                    valueStart = 2;
                    mustEscape = false;
                    break;

                default:
                    return TokenizationFailure.Instance;
            }

            valueStart += source.Skip(valueStart, " \t");

            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            if (value.IsEmpty)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new RenderedExpressionToken
                {
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Consume(valueStart + value.Length),
                    MustEscape = mustEscape
                }
            );
        }
    }
}
