/********************************************************************************
* Tokens.RenderedExpression.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a rendered expression token for buffered C# output.
    /// </summary>
    /// <example><code><![CDATA[= pageTitle]]></code></example>
    internal sealed record RenderedExpressionToken : RenderedValueToken
    {
        public static bool TryTokenize(LexerState state, out RenderedExpressionToken token)
        {
            token = null!;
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

            token = new RenderedExpressionToken
            {
                Expression = ReadExpression(source, valueStart, out SourceSpan expressionSource, out int tokenEnd),
                ExpressionSource = expressionSource,
                SourceSpan = new
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                ),
                MustEscape = mustEscape
            };

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(MustEscape ? "= " : "!= ");
            output.Write(Expression.ToFullString());
        }
    }
}
