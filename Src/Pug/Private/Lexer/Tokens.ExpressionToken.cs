/********************************************************************************
* Tokens.ExpressionToken.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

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
        private static bool TryParseExpression
        (
            LexerState state,
            int start,
            bool consumeFullText,
            out ExpressionSyntax node,
            out int inputEnd
        )
        {
            SourceReader source = state.Source;
            string input = ReadExpressionInput(source, start);
            inputEnd = start + input.Length;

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
                    .FirstOrDefault(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error)?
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

                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidExpression,
                    Resources.ValueToken_InvalidExpression,
                    // Adding start converts the selected input-relative offset to a SourceReader offset.
                    source.GetLocation(start + offset),
                    source.Document
                );
                return false;
            }

            return true;
        }
        #endregion

        /// <summary>
        /// Reads a complete logical-line expression, retaining malformed syntax and reporting its error.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="expression">The parsed expression, including malformed syntax when present.</param>
        /// <param name="tokenEnd">The source-relative offset at the logical line boundary.</param>
#if DEBUG
        internal
#endif
        protected static void ReadLineExpression(LexerState state, int start, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd)
        {
            TryParseExpression(state, start, consumeFullText: true, out ExpressionSyntax node, out tokenEnd);
            expression = new CSharpSyntax<ExpressionSyntax>(state.Source, start, node)
                .WithoutOuterWhitespaceTrivia();
        }

        /// <summary>
        /// Reads a block-header expression, retaining malformed syntax and reporting its error.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="expression">The parsed expression, including malformed syntax when present.</param>
        /// <param name="tokenEnd">The expression boundary, or the logical line boundary when malformed.</param>
        /// <remarks>
        /// A valid expression may end before an inline block expansion. On error, the remainder of
        /// the logical line belongs to this token because the expansion boundary cannot be trusted.
        /// </remarks>
#if DEBUG
        internal
#endif
        protected static void ReadBlockExpression(LexerState state, int start, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd)
        {
            SourceReader source = state.Source;
            bool valid = TryParseExpression(state, start, consumeFullText: false, out ExpressionSyntax node, out int inputEnd);

            if (valid)
            {
                tokenEnd = start + node.GetLastToken(includeZeroWidth: true).FullSpan.End;
                tokenEnd += source.Skip(tokenEnd, c_inlineWhitespaceCharacters);

                if (!source.IsEndOfLine(tokenEnd) && source.Peek(tokenEnd) is not ':')
                {
                    state.Diagnostics.AddLexerError
                    (
                        DiagnosticCode.InvalidExpression,
                        Resources.ValueToken_InvalidExpression,
                        source.GetLocation(tokenEnd),
                        source.Document
                    );
                    tokenEnd = inputEnd;
                }
            }
            else
                tokenEnd = inputEnd;

            expression = new CSharpSyntax<ExpressionSyntax>(source, start, node)
                .WithoutOuterWhitespaceTrivia();
        }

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
            if (!TryParseExpression(state, start, consumeFullText, out ExpressionSyntax node, out _))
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
        /// <param name="expression">The parsed expression without outer whitespace trivia, including malformed syntax when the terminator is recognized; otherwise, <see langword="null"/>.</param>
        /// <param name="tokenEnd">The source-relative offset immediately after the terminator on success; otherwise, zero.</param>
        /// <returns><see langword="true"/> when the terminator is recognized, even if the expression has errors; otherwise, <see langword="false"/>.</returns>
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

            bool valid = TryParseExpression(state, start, consumeFullText: false, out ExpressionSyntax node, out _);

            SourceReader source = state.Source;

            int expressionEnd = start + node.GetLastToken(includeZeroWidth: true).FullSpan.End;

            // After a continuation, Roslyn can attach indentation to the terminator as
            // leading trivia instead of including it in the expression's trailing trivia.
            expressionEnd += source.Skip(expressionEnd, c_inlineWhitespaceCharacters);

            if (source.Peek(expressionEnd) != terminator)
            {
                // TODO: Recover malformed expressions whose closer became skipped C# trivia
                // without treating nested C# delimiters as PUG boundaries.
                if (valid)
                {
                    state.Diagnostics.AddLexerError
                    (
                        DiagnosticCode.InvalidExpression,
                        Resources.ValueToken_InvalidExpression,
                        source.GetLocation(expressionEnd),
                        source.Document
                    );
                }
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
