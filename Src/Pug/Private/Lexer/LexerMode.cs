/********************************************************************************
* LexerMode.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Pug.Lexer
{
    /// <summary>
    /// Tries to extract one token of a concrete type.
    /// </summary>
    internal delegate TokenizationResult TryTokenizeDelegate<TToken>(LexerState state, out TToken token) where TToken : Token;

    /// <summary>
    /// Tries to extract a composite sequence of tokens.
    /// </summary>
    internal delegate TokenizationResult TryTokenizeCompositeDelegate(LexerState state, IList<Token> tokens);

    /// <summary>
    /// Defines the ordered tokenization rules enabled in a lexer mode.
    /// </summary>
    internal sealed partial class LexerMode
    {
        private IList<Registration> _registrations = [];

        /// <summary>
        /// Describes one tokenization attempt and the registrations enabled after
        /// it succeeds.
        /// </summary>
        private sealed record Registration
        (
            TryTokenizeCompositeDelegate TryTokenize,
            LexerMode NextMode,
            IReadOnlyList<string> ExpectedTokenNames
        );

        /// <summary>
        /// Gets the distinct token names expected by this mode in ordinal order.
        /// </summary>
        public IReadOnlyList<string> ExpectedTokenNames
        {
            get
            {
                if (field is null)
                {
                    IReadOnlyList<string> result =
                    [
                        .._registrations
                            .SelectMany(static registration => registration.ExpectedTokenNames)
                            .Distinct(StringComparer.Ordinal)
                            .OrderBy(static tokenName => tokenName, StringComparer.Ordinal)
                    ];

                    if (!_registrations.IsReadOnly)
                        return result;

                    field = result;
                }
                return field;
            }
        }

        /// <summary>
        /// Freezes this mode and every mode reachable through its registrations.
        /// </summary>
        /// <returns>This lexer mode.</returns>
        public LexerMode Freeze()
        {
            if (!_registrations.IsReadOnly)
            {
                _registrations = _registrations.ToImmutableList();

                foreach (Registration registration in _registrations)
                    registration.NextMode.Freeze();
            }

            return this;
        }

        /// <summary>
        /// Appends the rules in <paramref name="mode"/> while preserving their order and continuations.
        /// </summary>
        /// <param name="mode">The lexer mode whose rules are appended.</param>
        /// <returns>This lexer mode.</returns>
        public LexerMode Include(LexerMode mode)
        {
            foreach (Registration registration in mode._registrations)
                _registrations.Add(registration);

            return this;
        }

        /// <summary>
        /// Registers a token that continues in this mode, using its type name in failure diagnostics.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="tryTokenize">The strongly typed tokenization rule.</param>
        /// <returns>This lexer mode.</returns>
        public LexerMode Register<TToken>(TryTokenizeDelegate<TToken> tryTokenize) where TToken : Token =>
            Register(tryTokenize, this);

        /// <summary>
        /// Registers a token that continues in this mode, with the supplied failure-diagnostic names.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="tryTokenize">The strongly typed tokenization rule.</param>
        /// <param name="expectedTokenNames">The token names used in failure diagnostics.</param>
        /// <returns>This lexer mode.</returns>
        public LexerMode Register<TToken>(TryTokenizeDelegate<TToken> tryTokenize, params IReadOnlyList<string> expectedTokenNames) where TToken : Token =>
            Register(tryTokenize, this, expectedTokenNames);

        /// <summary>
        /// Registers a token using its type name in failure diagnostics.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="tryTokenize">The strongly typed tokenization rule.</param>
        /// <param name="next">The lexer mode enabled after a successful match.</param>
        /// <returns>This lexer mode.</returns>
        public LexerMode Register<TToken>(TryTokenizeDelegate<TToken> tryTokenize, LexerMode next) where TToken : Token =>
            Register(tryTokenize, next, [typeof(TToken).Name]);

        /// <summary>
        /// Registers a token with the supplied failure-diagnostic names.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="tryTokenize">The strongly typed tokenization rule.</param>
        /// <param name="next">The lexer mode enabled after a successful match.</param>
        /// <param name="expectedTokenNames">The token names used in failure diagnostics.</param>
        /// <returns>This lexer mode.</returns>
        public LexerMode Register<TToken>(TryTokenizeDelegate<TToken> tryTokenize, LexerMode next, params IReadOnlyList<string> expectedTokenNames) where TToken : Token
        {
            _registrations.Add
            (
                new Registration
                (
                    (state, tokens) =>
                    {
                        int diagnosticStart = state.Diagnostics.Count;

                        TokenizationResult result = tryTokenize(state, out TToken token);

                        if (result is TokenizationResult.Matched)
                        {
                            Token recognizedToken = token;

                            if (state.Diagnostics.Count > diagnosticStart)
                                recognizedToken = recognizedToken with
                                {
                                    Diagnostics = state.Diagnostics.ToReadOnlyList(diagnosticStart)
                                };

                            tokens.Add(recognizedToken);
                        }

                        return result;
                    },
                    next,
                    [.. expectedTokenNames]
                )
            );

            return this;
        }

        /// <summary>
        /// Registers a rule that may emit multiple token types.
        /// </summary>
        /// <param name="tryTokenize">The composite tokenization rule.</param>
        /// <param name="next">The lexer mode enabled after a successful match.</param>
        /// <param name="expectedTokenNames">The token names used in failure diagnostics.</param>
        /// <returns>This lexer mode.</returns>
        public LexerMode RegisterComposite(TryTokenizeCompositeDelegate tryTokenize, LexerMode next, params IReadOnlyList<string> expectedTokenNames)
        {
            _registrations.Add
            (
                new Registration(tryTokenize, next, [.. expectedTokenNames])
            );
            return this;
        }

        /// <summary>
        /// Tries the registrations in order and uses the continuation of the
        /// first successful match.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <param name="tokens">The collection receiving the extracted token(s).</param>
        /// <param name="nextMode">The mode enabled after a successful match; otherwise, <see langword="null"/>.</param>
        /// <returns>
        /// <see cref="TokenizationResult.Matched"/> if a registration matched,
        /// <see cref="TokenizationResult.NoMatch"/> if none matched, or
        /// <see cref="TokenizationResult.Error"/> if a registration reported an error.
        /// </returns>
        public TokenizationResult TryTokenize(LexerState state, IList<Token> tokens, out LexerMode nextMode)
        {
            foreach (Registration registration in _registrations)
            {
                TokenizationResult result = registration.TryTokenize(state, tokens);

                if (result is TokenizationResult.NoMatch)
                    continue;

                nextMode = result is TokenizationResult.Matched ? registration.NextMode : null!;
                return result;
            }

            nextMode = null!;
            return TokenizationResult.NoMatch;
        }
    }
}
