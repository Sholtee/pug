/********************************************************************************
* Lexer.cs                                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Extracts tokens from source text.
    /// </summary>
    internal static class Lexer
    {
        /// <summary>
        /// Extracts tokens from the supplied source using <see cref="LexerMode.Preamble"/> registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <param name="parseOptions">The options used to parse embedded C#, or the latest supported language version when omitted.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        /// <exception cref="SourceException">Thrown during enumeration when the source cannot be tokenized.</exception>
        public static IEnumerable<Token> Tokenize(SourceReader source, int indentationOffset = 0, CSharpParseOptions? parseOptions = null, CancellationToken cancellationToken = default) =>
            Tokenize(source, LexerMode.Preamble, indentationOffset, parseOptions, cancellationToken);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <param name="parseOptions">The options used to parse embedded C#, or the latest supported language version when omitted.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        /// <exception cref="SourceException">Thrown during enumeration when the source cannot be tokenized.</exception>
        public static IEnumerable<Token> Tokenize(SourceReader source, LexerMode mode, CSharpParseOptions? parseOptions = null, CancellationToken cancellationToken = default) =>
            Tokenize(source, mode, indentationOffset: 0, parseOptions: parseOptions, cancellationToken: cancellationToken);

        /// <summary>
        /// Extracts tokens from the supplied source using the specified registrations and indentation offset.
        /// </summary>
        /// <param name="source">The source text being tokenized.</param>
        /// <param name="mode">The initial lexer mode.</param>
        /// <param name="indentationOffset">The indentation width added to structural indentation tokens.</param>
        /// <param name="parseOptions">The options used to parse embedded C#, or the latest supported language version when omitted.</param>
        /// <param name="cancellationToken">A token that can cancel tokenization.</param>
        /// <returns>A lazy sequence of extracted tokens.</returns>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is canceled during enumeration.</exception>
        /// <exception cref="SourceException">Thrown during enumeration when the source cannot be tokenized.</exception>
        public static IEnumerable<Token> Tokenize
        (
            SourceReader source,
            LexerMode mode,
            int indentationOffset,
            CSharpParseOptions? parseOptions = null,
            CancellationToken cancellationToken = default
        )
        {
            LexerState state = new(source, indentationOffset, parseOptions);
            List<Token> tokens = [];

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                tokens.Clear();

                if (!mode.TryTokenize(state, tokens, out LexerMode nextMode))
                    throw new SourceException
                    (
                        string.Format
                        (
                            Resources.Culture,
                            Resources.Token_Expected,
                            string.Join(", ", mode.ExpectedTokenNames)
                        ),
                        source.Location,
                        source.Document
                    );

                for (int index = 0; index < tokens.Count; index++)
                    yield return tokens[index];

                if (tokens.Count > 0 && tokens[^1] is EosToken)
                    yield break;

                mode = nextMode;
            }
        }
    }
}
