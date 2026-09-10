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
        protected static bool TryRead
        (
            LexerState state,
            string keyword,
            out CSharpSyntax<ExpressionSyntax> expression,
            out SourceSpan tokenSource
        )
        {
            SourceReader source = state.Source;

            if (TryReadBlockKeywordExpression(source, keyword, out expression, out int tokenEnd))
            {
                tokenSource = new(source.Document, source.Location, source.Consume(tokenEnd));
                return true;
            }

            tokenSource = default;
            return false;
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

        public static bool TryTokenize(LexerState state, out IfToken token)
        {
            if (!TryRead(state, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out SourceSpan tokenSource))
            {
                token = null!;
                return false;
            }

            token = new IfToken
            {
                Expression = expression,
                SourceSpan = tokenSource
            };
            return true;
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

        public static bool TryTokenize(LexerState state, out UnlessToken token)
        {
            if (!TryRead(state, c_keyword, out CSharpSyntax<ExpressionSyntax> expression, out SourceSpan tokenSource))
            {
                token = null!;
                return false;
            }

            token = new UnlessToken
            {
                Expression = expression,
                SourceSpan = tokenSource
            };
            return true;
        }

        public override void WriteTo(ITextOutput output) => WriteTo(c_keyword, output);
    }
}
