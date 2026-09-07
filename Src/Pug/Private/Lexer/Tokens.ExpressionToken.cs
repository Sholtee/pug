/********************************************************************************
* Tokens.ExpressionToken.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Base type for tokens that read C# expressions.
    /// </summary>
    internal abstract record ExpressionToken : Token
    {
        #region Private
        private static string ReadExpressionInput(SourceReader source, int start)
        {
            int lineStart = start;
            StringBuilder? normalized = null;

            while (true)
            {
                ReadOnlySpan<char> line = source.ReadUntil(lineStart, c_lineBreakCharacters);

                int
                    expressionEnd = lineStart + line.Length,
                    lineBreakLength = !line.IsEmpty && line[^1] is '`'
                        ? source.GetLineBreakLength(expressionEnd)
                        : 0;

                if (lineBreakLength is 0)
                {
                    if (normalized is null)
                        return source.Read(start, expressionEnd - start).ToString();

                    source.AppendTo(normalized, lineStart, line.Length);
                    return normalized.ToString();
                }

                normalized ??= new StringBuilder(line.Length + lineBreakLength);
                source.AppendTo(normalized, lineStart, line.Length - 1);

                // Roslyn does not recognize PUG's continuation marker. Replace it with a
                // same-width whitespace placeholder instead of removing it so syntax spans,
                // token boundaries, and diagnostic offsets stay aligned with the source.
                source.AppendTo(normalized.Append(' '), expressionEnd, lineBreakLength);

                lineStart = expressionEnd + lineBreakLength;
            }
        }

        private static ExpressionSyntax ParseExpression(SourceReader source, int start, bool consumeFullText)
        {
            string input = ReadExpressionInput(source, start);

            ExpressionSyntax node = SyntaxFactory.ParseExpression
            (
                input,
                offset: 0,
                options: CSharpParseOptions.Default,
                consumeFullText
            );

            int? errorOffset = node.IsMissing
                ? input.Length - input.AsSpan().TrimStart(c_inlineWhitespaceCharacters).Length
                : node
                    .GetDiagnostics()
                    .FirstOrDefault(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)?
                    .Location.SourceSpan.Start;

            if (errorOffset is { } offset)
            {
                if (consumeFullText && offset is 0 && node.Span.End > 0)
                {
                    ReadOnlySpan<char> trailingInput = input.AsSpan(node.Span.End);
                    int trailingTokenOffset = node.Span.End + trailingInput.Length - trailingInput.TrimStart(c_inlineWhitespaceCharacters).Length;

                    // Roslyn may attach an unexpected trailing token as skipped trivia and
                    // report the diagnostic on the valid expression at offset zero. Point at
                    // the first non-whitespace character after that parsed expression instead.
                    if (trailingTokenOffset < input.Length)
                        offset = trailingTokenOffset;
                }

                throw new SourceException
                (
                    Resources.ValueToken_InvalidExpression,
                    // Adding start converts the selected input-relative offset to a SourceReader offset.
                    source.GetLocation(start + offset),
                    source.Document
                );
            }

            return node;
        }

        private static ExpressionSyntax TrimTrailingWhitespaceTrivia(ExpressionSyntax expression)
        {
            SyntaxTriviaList trailingTrivia = expression.GetTrailingTrivia();
            while (trailingTrivia.Count > 0 && trailingTrivia[^1].IsKind(SyntaxKind.WhitespaceTrivia))
                trailingTrivia = trailingTrivia.RemoveAt(trailingTrivia.Count - 1);

            return expression.WithTrailingTrivia(trailingTrivia);
        }

        private static ExpressionSyntax TrimLeadingWhitespaceTrivia(ExpressionSyntax expression)
        {
            SyntaxTriviaList leadingTrivia = expression.GetLeadingTrivia();
            while (leadingTrivia.Count > 0 && leadingTrivia[0].IsKind(SyntaxKind.WhitespaceTrivia))
                leadingTrivia = leadingTrivia.RemoveAt(0);

            return expression.WithLeadingTrivia(leadingTrivia);
        }

        /// <summary>
        /// Removes outer whitespace trivia while preserving comments.
        /// </summary>
        /// <param name="expression">The expression to trim.</param>
        /// <returns>The expression without leading or trailing whitespace trivia.</returns>
        private static ExpressionSyntax TrimOuterWhitespaceTrivia(ExpressionSyntax expression) => TrimTrailingWhitespaceTrivia
        (
            TrimLeadingWhitespaceTrivia(expression)
        );
        #endregion

        /// <summary>
        /// Reads a C# expression, including lines joined by an explicit continuation marker.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the parsed expression.</param>
        /// <returns>The parsed expression without outer whitespace trivia.</returns>
        /// <remarks>A backtick immediately followed by a line break continues the expression on the next physical line.</remarks>
#if DEBUG
        internal
#endif
        protected static ExpressionSyntax ReadExpression(SourceReader source, int start, out int tokenEnd) =>
            ReadExpression(source, start, false, out tokenEnd);

        /// <summary>
        /// Reads a complete rendered expression and captures its token span before trimming outer trivia.
        /// </summary>
        protected static ExpressionSyntax ReadExpression(SourceReader source, int start, out SourceSpan expressionSource, out int tokenEnd)
        {
            ExpressionSyntax node = ParseExpression(source, start, consumeFullText: true);
            expressionSource = new
            (
                source.Document,
                source.GetLocation(start + node.SpanStart),
                source.GetLocation(start + node.Span.End)
            );
            tokenEnd = start + node.GetLastToken(includeZeroWidth: true).FullSpan.End;
            return TrimOuterWhitespaceTrivia(node);
        }

        /// <summary>
        /// Reads a C# expression, including lines joined by an explicit continuation marker.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the parsed expression.</param>
        /// <param name="consumeFullText">Whether all text before the uncontinued line boundary must belong to the expression.</param>
        /// <returns>The parsed expression without outer whitespace trivia.</returns>
        /// <remarks>A backtick immediately followed by a line break continues the expression on the next physical line.</remarks>
#if DEBUG
        internal
#endif
        protected static ExpressionSyntax ReadExpression(SourceReader source, int start, bool consumeFullText, out int tokenEnd)
        {
            ExpressionSyntax node = ParseExpression
            (
                source,
                start,
                consumeFullText
            );

            int parsedExpressionEnd = node.GetLastToken(includeZeroWidth: true).FullSpan.End;

            if (!consumeFullText)
            {
                // Roslyn attaches separator whitespace to a partially consumed expression as trailing
                // trivia. Exclude it from the token boundary.
                ReadOnlySpan<char> expression = source.Read(start, parsedExpressionEnd);
                parsedExpressionEnd -= expression.Length - expression.TrimEnd(c_inlineWhitespaceCharacters).Length;
            }

            tokenEnd = start + parsedExpressionEnd;

            // Outer whitespace remains part of the consumed source but not the parsed expression.
            return TrimOuterWhitespaceTrivia(node);
        }

        /// <summary>
        /// Reads a C# expression followed by the expected terminator, including explicitly continued lines.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="terminator">The character that must immediately follow the expression and its trivia.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the terminator.</param>
        /// <returns>The parsed expression without outer whitespace trivia.</returns>
#if DEBUG
        internal
#endif
        protected static ExpressionSyntax ReadExpression(SourceReader source, int start, char terminator, out int tokenEnd)
        {
            ExpressionSyntax node = ParseExpression
            (
                source,
                start,
                consumeFullText: false
            );

            int expressionEnd = node.GetLastToken(includeZeroWidth: true).FullSpan.End;
            if (source.Peek(start + expressionEnd) != terminator)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + expressionEnd), source.Document);

            tokenEnd = start + expressionEnd + 1;

            // Outer whitespace remains part of the consumed source but not the parsed expression.
            return TrimOuterWhitespaceTrivia(node);
        }

        /// <summary>
        /// Gets the <see cref="ExpressionSyntax"/> captured by the token.
        /// </summary>
        public required ExpressionSyntax Expression { get; init; }
    }
}
