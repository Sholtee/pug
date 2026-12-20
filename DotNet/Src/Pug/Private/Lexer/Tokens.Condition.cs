/********************************************************************************
* Tokens.Condition.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Begins a conditional chain with an <c>if</c> or <c>unless</c> expression.
    /// </summary>
    internal sealed record ConditionToken : KeywordExpressionToken
    {
        private const string
            c_if = "if",
            c_unless = "unless";

        /// <summary>
        /// Gets whether the opening keyword is <c>unless</c>, which negates this branch's condition.
        /// </summary>
        public required bool IsNegated { get; init; }

        public static TokenizationResult TryTokenize(LexerState state, out ConditionToken token)
        {
            SourceReader source = state.Source;
            bool isNegated = source.Peek(0) is 'u';
            TokenizationResult result = TryReadBlockKeywordExpression
            (
                state,
                isNegated ? c_unless : c_if,
                out CSharpSyntax<ExpressionSyntax> expression,
                out int tokenEnd
            );

            token = result is not TokenizationResult.Matched ? null! : new ConditionToken
            {
                IsNegated = isNegated,
                Expression = expression,
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(tokenEnd)
                )
            };
            return result;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(IsNegated ? c_unless : c_if);
            output.Write(" ");
            output.Write
            (
                Expression.Syntax.ToFullString()
            );
        }
    }
}
