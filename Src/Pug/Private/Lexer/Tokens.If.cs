/********************************************************************************
* Tokens.If.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Base type for tokens that begin a conditional chain.
    /// </summary>
    internal abstract record ConditionToken : KeywordExpressionToken
    {
        protected static TokenizationResult TryRead(LexerState state, string keyword, out CSharpSyntax<ExpressionSyntax> expression, out SourceSpan tokenSource)
        {
            SourceReader source = state.Source;

            TokenizationResult result = TryReadBlockKeywordExpression(state, keyword, out expression, out int tokenEnd);

            tokenSource = result is not TokenizationResult.Matched ? default : new SourceSpan
            (
                source.Document,
                source.Location,
                source.Consume(tokenEnd)
            );

            return result;
        }

        protected void WriteTo(string keyword, ITextOutput output)
        {
            output.Write($"{keyword} ");
            output.Write(Expression.Syntax.ToFullString());
        }
    }

    /// <summary>
    /// Represents an <c>if</c> token that begins a conditional chain.
    /// </summary>
    /// <example><code><![CDATA[if user.IsAdmin]]></code></example>
    internal sealed record IfToken : ConditionToken
    {
        private const string c_keyword = "if";

        public static TokenizationResult TryTokenize(LexerState state, out IfToken token)
        {
            TokenizationResult result = TryRead(state, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out SourceSpan tokenSource);

            token = result is not TokenizationResult.Matched ? null! : new IfToken
            {
                Expression = expression,
                SourceSpan = tokenSource
            };

            return result;
        }

        public override void WriteTo(ITextOutput output) => WriteTo(c_keyword, output);
    }

    /// <summary>
    /// Represents an <c>unless</c> token that begins a negated conditional chain.
    /// </summary>
    /// <example><code><![CDATA[unless user.IsAdmin]]></code></example>
    internal sealed record UnlessToken : ConditionToken
    {
        private const string c_keyword = "unless";

        public static TokenizationResult TryTokenize(LexerState state, out UnlessToken token)
        {
            TokenizationResult result = TryRead(state, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out SourceSpan tokenSource);

            token = result is not TokenizationResult.Matched ? null! : new UnlessToken
            {
                Expression = expression,
                SourceSpan = tokenSource
            };

            return result;
        }

        public override void WriteTo(ITextOutput output) => WriteTo(c_keyword, output);
    }
}
