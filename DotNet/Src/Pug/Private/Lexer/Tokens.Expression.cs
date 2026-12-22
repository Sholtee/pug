/********************************************************************************
* Tokens.Expression.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.Lexer
{
    using CodeAnalysis;
    using Properties;

    /// <summary>
    /// Base type for tokens that read C# input with explicit line continuations.
    /// </summary>
    internal abstract record CSharpInputToken : Token
    {
        /// <summary>
        /// Reads C# input from the specified offset, including explicitly continued lines.
        /// </summary>
        /// <param name="state">The tokenization context containing the source and temporary buffer pool.</param>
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
        protected static string ReadExpressionInput(LexerState state, int start)
        {
            SourceReader source = state.Source;
            StringBuilder? normalized = null;

            try
            {
                for (int expressionEnd, lineBreakLength, lineStart = start; ; lineStart = expressionEnd + lineBreakLength)
                {
                    ReadOnlySpan<char> line = source.ReadUntil(lineStart, c_lineBreakCharacters);

                    expressionEnd = lineStart + line.Length;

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

                    normalized ??= state.StringBuilderPool.Rent();
                    source.AppendTo(normalized, lineStart, line.Length - 1);

                    // Roslyn does not recognize Pug's continuation marker. Replace it with a
                    // same-width whitespace placeholder instead of removing it so syntax spans,
                    // token boundaries, and diagnostic offsets stay aligned with the source.
                    source.AppendTo
                    (
                        normalized.Append(' '),
                        expressionEnd,
                        lineBreakLength
                    );
                }
            }
            finally
            {
                if (normalized is not null)
                    state.StringBuilderPool.Return(normalized);
            }
        }
    }

    /// <summary>
    /// Base type for tokens that read C# expressions.
    /// </summary>
    internal abstract record ExpressionToken : CSharpInputToken
    {
        #region Private
        // Outer whitespace remains part of the consumed source but not the parsed expression.
        private static CSharpSyntax<ExpressionSyntax> CreateExpression(SourceReader source, int start, ExpressionSyntax node) => new CSharpSyntax<ExpressionSyntax>(source, start, node)
            .WithoutOuterWhitespaceTrivia();

        /// <summary>
        /// Gets the source-relative expression boundary after any inline separator whitespace.
        /// </summary>
        private static int GetExpressionEnd(SourceReader source, int start, ExpressionSyntax node)
        {
            int expressionEnd = start + node.GetLastToken(includeZeroWidth: true).FullSpan.End;

            // After a continuation, Roslyn can attach indentation to the following delimiter as
            // leading trivia instead of including it in the expression's trailing trivia.
            return expressionEnd + source.Skip(expressionEnd, c_inlineWhitespaceCharacters);
        }

        /// <summary>
        /// Parses an expression and records syntax errors in the lexer diagnostics.
        /// </summary>
        /// <remarks>
        /// Always assigns a non-null syntax node to <paramref name="node"/>, even when returning <see langword="false"/>.
        /// The node may be missing or malformed and remains available for error recovery.
        /// </remarks>
        /// <returns><see langword="true"/> if the parsed fragment has no syntax errors; otherwise, <see langword="false"/>.</returns>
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
            string input = ReadExpressionInput(state, start);
            inputEnd = start + input.Length;

            node = SyntaxFactory.ParseExpression
            (
                input,
                offset: 0,
                options: state.ParseOptions,
                consumeFullText: consumeFullText
            );

            // In Roslyn 5.12, CS1073 gets a negative start offset when a missing expression ends
            // in EndOfLineTrivia, so enumerating diagnostics throws.
            // Checking input.EndsWith('\n') misses cases like "return\n  " because Roslyn can
            // leave trailing spaces or comments outside the node.
            // In "return\n\n\n", Roslyn attaches only the first newline to the node, so slicing
            // at last.SpanStart excludes all three from the diagnostic parse.
            // Keep the original syntax for recovery.
            ExpressionSyntax diagnosticNode =
                consumeFullText &&
                node.IsMissing &&
                node.GetTrailingTrivia() is [.., SyntaxTrivia last] &&
                last.IsKind(SyntaxKind.EndOfLineTrivia)
                    ? SyntaxFactory.ParseExpression(input[..last.SpanStart], options: state.ParseOptions)
                    : node;

            int fragmentEnd = consumeFullText
                ? input.Length
                : diagnosticNode.GetLastToken(includeZeroWidth: true).FullSpan.End;

            bool valid = true;
            foreach (RoslynDiagnostic diagnostic in diagnosticNode.GetDiagnostics())
            {
                int offset = diagnostic.Location.SourceSpan.Start;

                if (diagnostic.Severity is not RoslynDiagnosticSeverity.Error || offset > fragmentEnd)
                    continue;

                if (consumeFullText)
                    offset = diagnostic.GetSourceOffset(diagnosticNode);
                else if (offset == fragmentEnd && diagnostic.Id is "CS1525")
                    // A partial parse can pin CS1525 before the next token's leading trivia.
                    // In "#{/* gap */ return}", the error belongs on "return".
                    offset += SyntaxFactory
                        .ParseTokens(input, offset, options: state.ParseOptions)
                        .First()
                        .SpanStart;

                state.Diagnostics.AddLexerError
                (
                    diagnostic,
                    source.GetLocation(start + offset),
                    source.Document
                );

                valid = false;
            }

            return valid;
        }
        #endregion

        /// <summary>
        /// Reads a complete logical-line expression, retaining malformed syntax and reporting its error.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="expression">The parsed expression, including malformed syntax when present.</param>
        /// <param name="tokenEnd">The source-relative offset at the logical line boundary.</param>
        /// <remarks>
        /// Always provides a non-null <paramref name="expression"/> and a usable <paramref name="tokenEnd"/> for continued parsing.
        /// Malformed syntax is a usable recovery result, so this method does not report success or failure.
        /// Errors are recorded separately in the lexer diagnostics.
        /// </remarks>
#if DEBUG
        internal
#endif
        protected static void ReadLineExpression(LexerState state, int start, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd)
        {
            TryParseExpression(state, start, consumeFullText: true, out ExpressionSyntax node, out tokenEnd);
            expression = CreateExpression(state.Source, start, node);
        }

        /// <summary>
        /// Reads a block-header expression, retaining malformed syntax and reporting its error.
        /// </summary>
        /// <param name="state">The source and C# parsing options for the current lexer run.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="expression">The parsed expression, including malformed syntax when present.</param>
        /// <param name="tokenEnd">The expression boundary, or the logical line boundary when malformed.</param>
        /// <remarks>
        /// Always provides a non-null <paramref name="expression"/> and a usable <paramref name="tokenEnd"/> for continued parsing.
        /// Malformed syntax is a usable recovery result, so this method does not report success or failure.
        /// Errors are recorded separately in the lexer diagnostics.
        /// </remarks>
#if DEBUG
        internal
#endif
        protected static void ReadBlockExpression(LexerState state, int start, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd)
        {
            SourceReader source = state.Source;
            bool valid = TryParseExpression(state, start, consumeFullText: false, out ExpressionSyntax node, out tokenEnd);

            if (valid)
            {
                int expressionEnd = GetExpressionEnd(source, start, node);

                if (source.IsEndOfLine(expressionEnd) || source.Peek(expressionEnd) is ':')
                    tokenEnd = expressionEnd;
                else
                    state.Diagnostics.AddLexerError
                    (
                        DiagnosticCode.InvalidExpression,
                        Resources.ValueToken_InvalidExpression,
                        source.GetLocation(expressionEnd),
                        source.Document
                    );
            }

            expression = CreateExpression(source, start, node);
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
            expression = CreateExpression(source, start, node);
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

            int expressionEnd = GetExpressionEnd(source, start, node);

            if (source.Peek(expressionEnd) != terminator)
            {
                // TODO: Recover malformed expressions whose closer became skipped C# trivia
                // without treating nested C# delimiters as Pug boundaries.
                if (valid)
                    state.Diagnostics.AddLexerError
                    (
                        DiagnosticCode.InvalidExpression,
                        Resources.ValueToken_InvalidExpression,
                        source.GetLocation(expressionEnd),
                        source.Document
                    );
                return false;
            }

            tokenEnd = expressionEnd + 1;

            expression = CreateExpression(source, start, node);
            return true;
        }

        /// <summary>
        /// Gets the <see cref="ExpressionSyntax"/> captured by the token.
        /// </summary>
        public required CSharpSyntax<ExpressionSyntax> Expression { get; init; }
    }
}
