/********************************************************************************
* Lexer.cs                                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Extracts tokens from source text.
    /// </summary>
    /// <remarks>
    /// Tokenization accumulates source errors and recovers to subsequent statements during enumeration.
    /// Consumers must check the diagnostic collection before using the recovered token sequence.
    /// Existing diagnostics do not affect token recognition.
    /// Independent enumerations may run concurrently with separate readers and diagnostic bags.
    /// Only immutable configuration and the thread-safe buffer pool are shared; enumerators own their working state.
    /// </remarks>
    internal sealed class Lexer(CSharpParseOptions parseOptions)
    {
        /// <summary>
        /// Gets the temporary buffer pool shared by this lexer's tokenizations.
        /// </summary>
#if DEBUG
        internal
#else
        private
#endif
        StringBuilderPool StringBuilderPool { get; } = new();

        /// <summary>
        /// Gets the immutable C# options shared by tokenization and its owner.
        /// </summary>
        public CSharpParseOptions ParseOptions => parseOptions;

        /// <summary>
        /// Extracts tokens from the supplied source using <see cref="LexerMode.Preamble"/> registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="diagnostics">The collection receiving tokenization diagnostics.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        public IEnumerable<Token> Tokenize(SourceReader source, DiagnosticBag diagnostics, int indentationOffset = 0, CancellationToken cancellationToken = default) =>
            Tokenize(source, LexerMode.Preamble, diagnostics, indentationOffset, cancellationToken);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <param name="diagnostics">The collection receiving tokenization diagnostics.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        public IEnumerable<Token> Tokenize(SourceReader source, LexerMode mode, DiagnosticBag diagnostics, CancellationToken cancellationToken = default) =>
            Tokenize(source, mode, diagnostics, indentationOffset: 0, cancellationToken: cancellationToken);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations and indentation offset.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <param name="diagnostics">The collection receiving tokenization diagnostics.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        public IEnumerable<Token> Tokenize
        (
            SourceReader source,
            LexerMode mode,
            DiagnosticBag diagnostics,
            int indentationOffset,
            CancellationToken cancellationToken = default
        )
        {
            LexerState state = new(source, diagnostics, StringBuilderPool, indentationOffset, parseOptions);
            List<Token> tokens = [];

            // Layout rules need a preceding line break to recognize a blank line.
            // Without one, spaces on the first line would start text and tabs would cause an error.
            if (mode == LexerMode.Preamble && source.Location is (1, 1))
            {
                cancellationToken.ThrowIfCancellationRequested();

                int whitespace = source.Skip(0, LineIndentation.InlineWhitespaceCharacters);

                if (whitespace > 0 && source.IsEndOfLine(whitespace))
                    source.Consume(whitespace);
            }

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                tokens.Clear();

                SourceLocation errorStart = source.Location;

                switch (mode.TryTokenize(state, tokens, out LexerMode nextMode))
                {
                    case TokenizationResult.NoMatch:
                        diagnostics.AddLexerError
                        (
                            DiagnosticCode.ExpectedToken,
                            string.Format
                            (
                                Resources.Culture,
                                Resources.Token_Expected,
                                string.Join(", ", mode.ExpectedTokenNames)
                            ),
                            source.Location,
                            source.Document
                        );
                        goto case TokenizationResult.Error;

                    case TokenizationResult.Error:
                        yield return ErrorToken.RecoverToStatementBoundary
                        (
                            state,
                            errorStart,
                            state.Indentation.CurrentIndent,
                            cancellationToken
                        );
                        mode = LexerMode.Statement;
                        break;

                    case TokenizationResult.Matched:
                        for (int index = 0; index < tokens.Count; index++)
                            yield return tokens[index];

                        if (tokens.Count > 0 && tokens[^1] is EosToken)
                            yield break;

                        mode = nextMode;
                        break;

                    case TokenizationResult result:
                        Debug.Fail($"Unknown {nameof(TokenizationResult)}: {result}");
                        break;
                }
            }
        }
    }
}
