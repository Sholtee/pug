/********************************************************************************
* Tokens.ExpressionToken.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Base type for tokens that read C# input with explicit line continuations.
    /// </summary>
    internal abstract record CSharpInputToken : Token
    {
        /// <summary>
        /// Reads C# input from the specified offset, including explicitly continued lines.
        /// </summary>
        /// <param name="source">The source containing the C# input.</param>
        /// <param name="start">The offset where the input starts.</param>
        /// <returns>The input up to the first non-continued line break or the end of the source.</returns>
        /// <remarks>
        /// Each backtick immediately followed by a line break is replaced with a space, preserving
        /// the line break and source offsets so parsed syntax and diagnostics remain aligned with the source.
        /// The terminating non-continued line break is excluded from the returned input.
        /// </remarks>
#if DEBUG
        internal
#endif
        protected static string ReadExpressionInput(SourceReader source, int start)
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
                        return line.ToString();

                    source.AppendTo(normalized, lineStart, line.Length);
                    return normalized.ToString();
                }

                normalized ??= new StringBuilder(line.Length + lineBreakLength);
                source.AppendTo(normalized, lineStart, line.Length - 1);

                // Roslyn does not recognize PUG's continuation marker. Replace it with a
                // same-width whitespace placeholder instead of removing it so syntax spans,
                // token boundaries, and diagnostic offsets stay aligned with the source.
                source.AppendTo
                (
                    normalized.Append(' '),
                    expressionEnd,
                    lineBreakLength
                );

                lineStart = expressionEnd + lineBreakLength;
            }
        }
    }

    /// <summary>
    /// Base type for tokens that read C# expressions.
    /// </summary>
    internal abstract record ExpressionToken : CSharpInputToken
    {
        #region Private
        private static bool TryParseExpression(LexerState state, int start, bool consumeFullText, [NotNullWhen(true)] out ExpressionSyntax? node)
        {
            SourceReader source = state.Source;
            string input = ReadExpressionInput(source, start);

            node = SyntaxFactory.ParseExpression
            (
                input,
                offset: 0,
                options: state.ParseOptions,
                consumeFullText: consumeFullText
            );

            int? errorOffset = node.IsMissing
                ? input.Length - input.AsSpan().TrimStart(c_inlineWhitespaceCharacters).Length
                : node
                    .GetDiagnostics()
                    .FirstOrDefault(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)?
                    .Location
                    .SourceSpan
                    .Start;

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

                state.Diagnostics.AddError
                (
                    Resources.ValueToken_InvalidExpression,
                    // Adding start converts the selected input-relative offset to a SourceReader offset.
                    source.GetLocation(start + offset),
                    source.Document
                );
                node = null;
                return false;
            }

            return true;
        }
        #endregion

        /// <summary>
        /// Reads a C# expression, including lines joined by an explicit continuation marker.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="consumeFullText">Whether all text before the uncontinued line boundary must belong to the expression.</param>
        /// <param name="expression">The parsed expression without outer whitespace trivia on success; otherwise, <see langword="null"/>.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the parsed expression on success; otherwise, zero.</param>
        /// <returns><see langword="true"/> on success; otherwise, <see langword="false"/> after reporting an error.</returns>
        /// <remarks>A backtick immediately followed by a line break continues the expression on the next physical line.</remarks>
#if DEBUG
        internal
#endif
        protected static bool TryReadExpression
        (
            LexerState state,
            int start,
            bool consumeFullText,
            [NotNullWhen(true)] out CSharpSyntax<ExpressionSyntax>? expression,
            out int tokenEnd
        )
        {
            if (!TryParseExpression(state, start, consumeFullText, out ExpressionSyntax? node))
            {
                expression = null;
                tokenEnd = 0;
                return false;
            }

            SourceReader source = state.Source;

            int parsedExpressionEnd = node.GetLastToken(includeZeroWidth: true).FullSpan.End;

            if (!consumeFullText)
            {
                // Roslyn attaches separator whitespace to a partially consumed expression as trailing
                // trivia. Exclude it from the token boundary.
                ReadOnlySpan<char> expressionText = source.Read(start, parsedExpressionEnd);
                parsedExpressionEnd -= expressionText.Length - expressionText.TrimEnd(c_inlineWhitespaceCharacters).Length;
            }

            tokenEnd = start + parsedExpressionEnd;
            // Outer whitespace remains part of the consumed source but not the parsed expression.
            expression = new CSharpSyntax<ExpressionSyntax>(source, start, node)
                .WithoutOuterWhitespaceTrivia();
            return true;
        }

        /// <summary>
        /// Reads a C# expression followed by the expected terminator, including explicitly continued lines.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="terminator">The character that must immediately follow the expression and its trivia.</param>
        /// <param name="expression">The parsed expression without outer whitespace trivia on success; otherwise, <see langword="null"/>.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the terminator on success; otherwise, zero.</param>
        /// <returns><see langword="true"/> on success; otherwise, <see langword="false"/> after reporting an error.</returns>
#if DEBUG
        internal
#endif
        protected static bool TryReadExpression
        (
            LexerState state,
            int start,
            char terminator,
            [NotNullWhen(true)] out CSharpSyntax<ExpressionSyntax>? expression,
            out int tokenEnd
        )
        {
            expression = null;
            tokenEnd = 0;

            if (!TryParseExpression(state, start, consumeFullText: false, out ExpressionSyntax? node))
                return false;

            SourceReader source = state.Source;

            int expressionEnd = start + node.GetLastToken(includeZeroWidth: true).FullSpan.End;

            // After a continuation, Roslyn can attach indentation to the terminator as
            // leading trivia instead of including it in the expression's trailing trivia.
            expressionEnd += source.Skip(expressionEnd, c_inlineWhitespaceCharacters);

            if (source.Peek(expressionEnd) != terminator)
            {
                state.Diagnostics.AddError
                (
                    Resources.ValueToken_InvalidExpression,
                    source.GetLocation(expressionEnd),
                    source.Document
                );
                return false;
            }

            tokenEnd = expressionEnd + 1;

            // Outer whitespace remains part of the consumed source but not the parsed expression.
            expression = new CSharpSyntax<ExpressionSyntax>(source, start, node)
                .WithoutOuterWhitespaceTrivia();
            return true;
        }

        /// <summary>
        /// Gets the <see cref="ExpressionSyntax"/> captured by the token.
        /// </summary>
        public required CSharpSyntax<ExpressionSyntax> Expression { get; init; }
    }
}
