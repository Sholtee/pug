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
        #region Private
        private const string
            c_lineEndChars = "\r\n",
            c_spaces = " \t";

        private static ExpressionSyntax ParseExpression(SourceReader source, int start, string input, bool consumeFullText)
        {
            ExpressionSyntax node = SyntaxFactory.ParseExpression
            (
                input,
                offset: 0,
                options: CSharpParseOptions.Default,
                consumeFullText
            );

            int errorOffset = GetErrorOffset();

            if (errorOffset >= 0)
            {
                if (consumeFullText && errorOffset is 0 && node.Span.End > 0)
                {
                    ReadOnlySpan<char> trailingInput = input.AsSpan(node.Span.End);
                    int trailingTokenOffset = node.Span.End + trailingInput.Length - trailingInput.TrimStart(c_spaces).Length;

                    // Roslyn may attach an unexpected trailing token as skipped trivia and
                    // report the diagnostic on the valid expression at offset zero. Point at
                    // the first non-whitespace character after that parsed expression instead.
                    if (trailingTokenOffset < input.Length)
                        errorOffset = trailingTokenOffset;
                }

                throw new LexerException
                (
                    Resources.ValueToken_InvalidExpression,
                    // Adding start converts the selected input-relative offset to a SourceReader offset.
                    source.GetLocation(start + errorOffset)
                );
            }

            return node;

            int GetErrorOffset()
            {
                // Roslyn reports positions relative to input. A missing expression has no useful
                // diagnostic span, so point at its first non-whitespace position. 

                if (node.IsMissing)
                    return input.Length - input.AsSpan().TrimStart(c_spaces).Length;

                if (node.GetDiagnostics().FirstOrDefault(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error) is { } diagnostic)
                    return diagnostic.Location.SourceSpan.Start;

                return -1;
            }
        }
        #endregion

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
            string input = source.ReadUntil(start, c_lineEndChars).ToString();
            ExpressionSyntax node = ParseExpression
            (
                source,
                start,
                input,
                consumeFullText
            );

            int parsedExpressionStart = consumeFullText ? node.FullSpan.Start : node.Span.Start;

            ReadOnlySpan<char> expression = input.AsSpan(parsedExpressionStart, node.FullSpan.End - parsedExpressionStart);

            if (!consumeFullText)
                expression = expression.TrimEnd(c_spaces);

            tokenEnd = start + parsedExpressionStart + expression.Length;

            return parsedExpressionStart is 0 && expression.Length == input.Length
                ? input
                : expression.ToString();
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
            string input = source.ReadUntil(start, c_lineEndChars).ToString();
            ExpressionSyntax node = ParseExpression
            (
                source,
                start,
                input,
                consumeFullText: false
            );

            int expressionEnd = node.FullSpan.End;
            if (source.Peek(start + expressionEnd) != terminator)
                throw new LexerException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + expressionEnd));

            tokenEnd = start + expressionEnd + 1;

            return input[..expressionEnd];
        }
    }
}
