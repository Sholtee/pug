/********************************************************************************
* RegistrationSet.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

namespace Pug.Lexer
{
    /// <summary>
    /// Tries to extract one token of a concrete type.
    /// </summary>
    internal delegate bool TryTokenize<TToken>(LexerState state, out TToken token) where TToken : Token;

    /// <summary>
    /// Tries to extract a composite sequence of tokens.
    /// </summary>
    internal delegate bool TryTokenizeComposite(LexerState state, IList<Token> tokens);

    /// <summary>
    /// Defines an ordered set of token registrations that may be attempted at a
    /// particular point during tokenization.
    /// </summary>
    internal sealed class RegistrationSet : ILexerMode
    {
        #region Private
        private readonly List<Registration> _registrations = [];

        /// <summary>
        /// Describes one tokenization attempt and the registrations enabled after
        /// it succeeds.
        /// </summary>
        private sealed record Registration
        (
            TryTokenizeComposite TryTokenize,
            ILexerMode NextMode,
            IReadOnlyList<string> ExpectedTokenNames
        );
        #endregion

        /// <inheritdoc />
        public IReadOnlyList<string> ExpectedTokenNames => _registrations
            .SelectMany(static registration => registration.ExpectedTokenNames)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static tokenName => tokenName, StringComparer.Ordinal)
            .ToList();

        /// <summary>
        /// Appends the registrations in <paramref name="registrations"/> while
        /// preserving their order and continuations.
        /// </summary>
        /// <param name="registrations">The registrations to append.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet Include(RegistrationSet registrations)
        {
            _registrations.AddRange(registrations._registrations);
            return this;
        }

        /// <summary>
        /// Registers a token using its type name in failure diagnostics.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="tryTokenize">The strongly typed tokenization rule.</param>
        /// <param name="next">The registrations enabled after a successful match.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet Register<TToken>(TryTokenize<TToken> tryTokenize, RegistrationSet next) where TToken : Token =>
            Register(tryTokenize, next, [typeof(TToken).Name]);

        /// <summary>
        /// Registers a token with the supplied failure-diagnostic names.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="tryTokenize">The strongly typed tokenization rule.</param>
        /// <param name="next">The registrations enabled after a successful match.</param>
        /// <param name="expectedTokenNames">The token names used in failure diagnostics.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet Register<TToken>(TryTokenize<TToken> tryTokenize, RegistrationSet next, params IReadOnlyList<string> expectedTokenNames) where TToken : Token
        {
            _registrations.Add
            (
                new Registration
                (
                    (state, tokens) =>
                    {
                        if (!tryTokenize(state, out TToken token))
                            return false;

                        tokens.Add(token);
                        return true;
                    },
                    next,
                    expectedTokenNames
                )
            );

            return this;
        }

        /// <summary>
        /// Registers a rule that may emit multiple token types.
        /// </summary>
        /// <param name="tryTokenize">The composite tokenization rule.</param>
        /// <param name="next">The registrations enabled after a successful match.</param>
        /// <param name="expectedTokenNames">The token names used in failure diagnostics.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet RegisterComposite(TryTokenizeComposite tryTokenize, RegistrationSet next, params IReadOnlyList<string> expectedTokenNames)
        {
            _registrations.Add(new Registration(tryTokenize, next, expectedTokenNames));
            return this;
        }

        /// <summary>
        /// Tries the registrations in order and uses the continuation of the
        /// first successful match.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <param name="tokens">The collection receiving the extracted token(s).</param>
        /// <param name="nextMode">The mode enabled after a successful match.</param>
        /// <returns><see langword="true"/> if a registration matched; otherwise, <see langword="false"/>.</returns>
        public bool TryTokenize(LexerState state, IList<Token> tokens, out ILexerMode nextMode)
        {
            foreach (Registration registration in _registrations)
            {
                if (!registration.TryTokenize(state, tokens))
                    continue;

                nextMode = registration.NextMode;
                return true;
            }

            nextMode = null!;
            return false;
        }
    }
}
