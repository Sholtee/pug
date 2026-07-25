/********************************************************************************
* Tokens.RenderedExpression.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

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

            valueStart += source.Skip(valueStart, c_inlineWhitespaceCharacters);

            if (source.IsEndOfLine(valueStart))
                return false;

            ExpressionSyntax expression = ReadExpression(source, valueStart, out int tokenEnd, consumeFullText: true);

            tokens.Add
            (
                new RenderedExpressionToken
                {
                    Start = source.Location,
                    Expression = expression,
                    End = source.Consume(tokenEnd),
                    MustEscape = mustEscape
                }
            );

            return true;
        }
    }
}
