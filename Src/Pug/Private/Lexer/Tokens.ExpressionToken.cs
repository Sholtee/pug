/********************************************************************************
* Tokens.ExpressionToken.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Base type for value tokens that read C# expressions.
    /// </summary>
    internal abstract record ExpressionToken : ValueToken
    {
        private static ExpressionSyntax ParseExpression(string input, bool consumeFullText)
        {
            ExpressionSyntax node = SyntaxFactory.ParseExpression(
                input,
                offset: 0,
                options: CSharpParseOptions.Default,
                consumeFullText);

            if (node.IsMissing || node.GetDiagnostics().Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
                throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

            return node;
        }

        /// <summary>
        /// Reads a C# expression from the current line.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the parsed expression.</param>
        /// <param name="consumeFullText">Whether all text before the line boundary must belong to the expression.</param>
        /// <returns>The parsed expression text.</returns>
        /// <remarks>Expressions cannot contain line breaks.</remarks>
#if DEBUG
        internal
#endif
        protected static string ReadExpression(SourceReader source, int start, out int tokenEnd, bool consumeFullText = false)
        {
            string input = source.ReadUntil(start, "\r\n").ToString();

            ExpressionSyntax node = ParseExpression(input, consumeFullText);

            int expressionStart = consumeFullText ? node.FullSpan.Start : node.Span.Start;

            ReadOnlySpan<char> expression = input.AsSpan
            (
                expressionStart,
                node.FullSpan.End - expressionStart
            );

            if (!consumeFullText)
                expression = expression.TrimEnd(" \t".AsSpan());

            tokenEnd = start + expressionStart + expression.Length;

            return expression.ToString();
        }

        /// <summary>
        /// Reads a C# expression followed by the expected terminator from the current line.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="terminator">The character that must immediately follow the expression and its trivia.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the terminator.</param>
        /// <returns>The parsed expression text, including its leading and trailing trivia.</returns>
#if DEBUG
        internal
#endif
        protected static string ReadExpression(SourceReader source, int start, char terminator, out int tokenEnd)
        {
            string input = source.ReadUntil(start, "\r\n").ToString();

            ExpressionSyntax node = ParseExpression(input, consumeFullText: false);

            int expressionEnd = node.FullSpan.End;
            if (source.Peek(start + expressionEnd) != terminator)
                throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

            tokenEnd = start + expressionEnd + 1;

            return input[..expressionEnd];
        }
    }
}
