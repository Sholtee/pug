/********************************************************************************
* Tokens.RenderedExpression.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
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

            valueStart += source.Skip(valueStart, c_inlineWhitespaceCharacters);

            if (source.IsEndOfLine(valueStart))
                return false;

            tokens.Add
            (
                new RenderedExpressionToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Expression = ReadExpression(source, valueStart, consumeFullText: true, out int tokenEnd),
                    End = source.Consume(tokenEnd),
                    MustEscape = mustEscape
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline(MustEscape ? "= " : "!= ");
            writer.WriteInline(Expression.ToFullString());
        }
    }
}
