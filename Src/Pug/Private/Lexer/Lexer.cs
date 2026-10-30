/********************************************************************************
* Lexer.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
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
    /// </remarks>
    internal static class Lexer
    {
        /// <summary>
        /// Extracts tokens from the supplied source using <see cref="LexerMode.Preamble"/> registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="diagnostics">The collection receiving tokenization diagnostics.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <param name="parseOptions">The options used to parse embedded C#, or the latest supported language version when omitted.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        public static IEnumerable<Token> Tokenize
        (
            SourceReader source,
            DiagnosticBag diagnostics,
            int indentationOffset = 0,
            CSharpParseOptions? parseOptions = null,
            CancellationToken cancellationToken = default
        ) => Tokenize(source, LexerMode.Preamble, diagnostics, indentationOffset, parseOptions, cancellationToken);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <param name="diagnostics">The collection receiving tokenization diagnostics.</param>
        /// <param name="parseOptions">The options used to parse embedded C#, or the latest supported language version when omitted.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        public static IEnumerable<Token> Tokenize
        (
            SourceReader source,
            LexerMode mode,
            DiagnosticBag diagnostics,
            CSharpParseOptions? parseOptions = null,
            CancellationToken cancellationToken = default
        ) => Tokenize(source, mode, diagnostics, indentationOffset: 0, parseOptions: parseOptions, cancellationToken: cancellationToken);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations and indentation offset.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <param name="diagnostics">The collection receiving tokenization diagnostics.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <param name="parseOptions">The options used to parse embedded C#, or the latest supported language version when omitted.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        public static IEnumerable<Token> Tokenize
        (
            SourceReader source,
            LexerMode mode,
            DiagnosticBag diagnostics,
            int indentationOffset,
            CSharpParseOptions? parseOptions = null,
            CancellationToken cancellationToken = default
        )
        {
            LexerState state = new(source, diagnostics, indentationOffset, parseOptions);
            List<Token> tokens = [];

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                tokens.Clear();

                SourceLocation errorStart = source.Location;
                int recoveryIndent = state.Indentation.CurrentIndent;
                TokenizationResult result = mode.TryTokenize(state, tokens, out LexerMode nextMode);

                switch (result)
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
                            recoveryIndent,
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

                    default:
                        Debug.Fail($"Unknown {nameof(TokenizationResult)}: {result}");
                        break;
                }
            }
        }
    }
}
