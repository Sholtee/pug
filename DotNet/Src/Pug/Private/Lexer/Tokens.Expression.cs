/********************************************************************************
* Tokens.Expression.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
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
        /// <summary>
        /// Keeps the original syntax and both source boundaries available for error recovery.
        /// </summary>
        private readonly record struct ParsedExpression(ExpressionSyntax Node, int ExpressionEnd, int InputEnd, bool IsValid)
        {
            // Outer whitespace remains part of the consumed source but not the parsed expression.
            public ExpressionResult ToResult(SourceReader source, int start, int tokenEnd) => new ExpressionResult
            (
                CSharpSyntax<ExpressionSyntax>.CreateTrimmed(source, start, Node),
                tokenEnd
            );
        }

        /// <summary>
        /// Parses an expression and records syntax errors in the lexer diagnostics.
        /// </summary>
        /// <remarks>
        /// ExpressionEnd includes trailing C# trivia. InputEnd marks the end of the logical line
        /// for recovery when a block header is malformed.
        /// </remarks>
        private static ParsedExpression ParseExpression(LexerState state, int start, bool consumeFullText)
        {
            SourceReader source = state.Source;

            string input = ReadExpressionInput(state, start);

            ExpressionSyntax node = SyntaxFactory.ParseExpression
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

            int expressionEnd = start + fragmentEnd;

            // After a continued newline or a missing expression, Roslyn can attach trivia to
            // the next token. Read it from the normalized input so backticks stay whitespace.
            if (fragmentEnd < input.Length && (fragmentEnd is 0 || input[fragmentEnd - 1] is '\n'))
                foreach (SyntaxTrivia trivia in SyntaxFactory.ParseLeadingTrivia(input, fragmentEnd))
                {
                    if (trivia.ContainsDiagnostics || trivia.IsDirective)
                        break;

                    expressionEnd += trivia.FullSpan.Length;
                }

            return new ParsedExpression(node, expressionEnd, start + input.Length, valid);
        }
        #endregion

#if DEBUG
        internal
#endif
        protected readonly record struct ExpressionResult(CSharpSyntax<ExpressionSyntax> Expression, int TokenEnd);

        /// <summary>
        /// Reads the complete logical line, retaining malformed syntax for recovery.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static ExpressionResult ReadLineExpression(LexerState state, int start)
        {
            ParsedExpression parsed = ParseExpression(state, start, consumeFullText: true);
            return parsed.ToResult(state.Source, start, parsed.InputEnd);
        }

        /// <summary>
        /// Reads a block header up to its expansion colon or the end of the logical line.
        /// Malformed headers retain their syntax and consume the entire logical line.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static ExpressionResult ReadBlockExpression(LexerState state, int start)
        {
            SourceReader source = state.Source;
            ParsedExpression parsed = ParseExpression(state, start, consumeFullText: false);
            int tokenEnd = parsed.InputEnd;

            if (parsed.IsValid)
            {
                if (source.IsEndOfLine(parsed.ExpressionEnd) || source.Peek(parsed.ExpressionEnd) is ':')
                    tokenEnd = parsed.ExpressionEnd;
                else
                    state.Diagnostics.AddLexerError
                    (
                        DiagnosticCode.InvalidExpression,
                        Resources.ValueToken_InvalidExpression,
                        source.GetLocation(parsed.ExpressionEnd),
                        source.Document
                    );
            }

            return parsed.ToResult(source, start, tokenEnd);
        }

        /// <summary>
        /// Reads a valid C# expression, requiring the entire logical line when <paramref name="consumeFullText"/> is set.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static bool TryReadExpression(LexerState state, int start, bool consumeFullText, out ExpressionResult result)
        {
            ParsedExpression parsed = ParseExpression(state, start, consumeFullText);
            if (!parsed.IsValid)
            {
                result = default;
                return false;
            }

            SourceReader source = state.Source;
            int tokenEnd = parsed.ExpressionEnd;

            if (!consumeFullText)
                // Leave separator whitespace for the next attribute.
                tokenEnd = start + source.Read(start, tokenEnd - start).TrimEnd(c_inlineWhitespaceCharacters).Length;

            result = parsed.ToResult(source, start, tokenEnd);
            return true;
        }

        /// <summary>
        /// Reads an expression and its terminator. A recognized terminator makes even malformed syntax usable.
        /// </summary>
#if DEBUG
        internal
#endif
        protected static bool TryReadExpression(LexerState state, int start, char terminator, out ExpressionResult result)
        {
            ParsedExpression parsed = ParseExpression(state, start, consumeFullText: false);
            SourceReader source = state.Source;

            if (source.Peek(parsed.ExpressionEnd) != terminator)
            {
                // TODO: Recover malformed expressions whose closer became skipped C# trivia
                // without treating nested C# delimiters as Pug boundaries.
                if (parsed.IsValid)
                    state.Diagnostics.AddLexerError
                    (
                        DiagnosticCode.InvalidExpression,
                        Resources.ValueToken_InvalidExpression,
                        source.GetLocation(parsed.ExpressionEnd),
                        source.Document
                    );

                result = default;
                return false;
            }

            result = parsed.ToResult(source, start, parsed.ExpressionEnd + 1);
            return true;
        }

        /// <summary>
        /// Gets the <see cref="ExpressionSyntax"/> captured by the token.
        /// </summary>
        public required CSharpSyntax<ExpressionSyntax> Expression { get; init; }
    }
}
