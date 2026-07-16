/********************************************************************************
* Tokens.RenderedExpression.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a rendered expression token for buffered C# output.
    /// </summary>
    /// <example><code><![CDATA[= pageTitle]]></code></example>
    internal sealed record RenderedExpressionToken : RenderedValueToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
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
                    return false;
            }

            valueStart += source.Skip(valueStart, " \t");

            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            if (value.IsEmpty)
                return false;

            tokens.Add
            (
                new RenderedExpressionToken
                {
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Consume(valueStart + value.Length),
                    MustEscape = mustEscape
                }
            );

            return true;
        }
    }
}
