/********************************************************************************
* RegistrationSet.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Pug.Internals
{
    internal interface ITokenizer
    {
        /// <summary>
        /// Tries the registrations in order and returns the first successful
        /// result with its continuation attached.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <returns>A success with its continuation, or a failure with the expected token names.</returns>
        TokenizationResult TryTokenize(LexerState state);
    }

    /// <summary>
    /// Defines an ordered set of token registrations that may be attempted at a
    /// particular point during tokenization.
    /// </summary>
    internal sealed class RegistrationSet : ITokenizer
    {
        private readonly List<Registration> _registrations = [];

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
        /// <param name="next">The registrations enabled after a successful match.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet Register<TToken>(RegistrationSet next) where TToken : Token =>
            Register<TToken>(next, [typeof(TToken).Name]);

        /// <summary>
        /// Registers a token with the supplied failure-diagnostic names.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="next">The registrations enabled after a successful match.</param>
        /// <param name="expectedTokenNames">The token names used in failure diagnostics.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet Register<TToken>(RegistrationSet next, IReadOnlyList<string> expectedTokenNames) where TToken : Token
        {
            Func<LexerState, TokenizationSuccess?> tokenizer = (Func<LexerState, TokenizationSuccess?>) typeof(TToken)
                .GetMethod
                (
                    "TryTokenize",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: [typeof(LexerState)],
                    modifiers: null
                )!
                .CreateDelegate(typeof(Func<LexerState, TokenizationSuccess>));

            _registrations.Add
            (
                new Registration(tokenizer, next, expectedTokenNames)
            );

            return this;
        }

        /// <summary>
        /// Tries the registrations in order and returns the first successful
        /// result with its continuation attached.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <returns>A success with its continuation, or a failure with the expected token names.</returns>
        public TokenizationResult TryTokenize(LexerState state)
        {
            foreach (Registration registration in _registrations)
            {
                object? previousModeState = state.ModeState;

                if (registration.TryTokenize(state) is TokenizationSuccess success)
                {
                    if (!ReferenceEquals(this, registration.Next) && ReferenceEquals(previousModeState, state.ModeState))
                        state.ModeState = null;

                    return success with { Next = registration.Next };
                }
            }

            return new TokenizationFailure
            (
                _registrations.SelectMany(static r => r.ExpectedTokenNames).ToList()
            );
        }

        /// <summary>
        /// Describes one tokenization attempt and the registrations enabled after
        /// it succeeds.
        /// </summary>
        private sealed record Registration
        (
            Func<LexerState, TokenizationSuccess?> TryTokenize,
            RegistrationSet Next,
            IReadOnlyList<string> ExpectedTokenNames
        );
    }
}
