/********************************************************************************
* RegistrationSet.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;

namespace Pug.Internals
{
    /// <summary>
    /// Exposes a read-only token registration set.
    /// </summary>
    internal interface IRegistrationSet
    {
        /// <summary>
        /// Tries the registrations in order and returns the first successful
        /// result together with its continuation.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <param name="success">The successful result, when a registration matches.</param>
        /// <param name="next">The registrations enabled after the match.</param>
        /// <param name="expectedTokenNames">The expected token names when no registration matches.</param>
        /// <returns><see langword="true"/> when a registration matches; otherwise, <see langword="false"/>.</returns>
        bool TryTokenize(LexerState state, [NotNullWhen(true)] out TokenizationSuccess? success, [NotNullWhen(true)] out IRegistrationSet? next, [NotNullWhen(false)] out IReadOnlyList<string>? expectedTokenNames);
    }

    /// <summary>
    /// Defines an ordered set of token registrations that may be attempted at a
    /// particular point during tokenization.
    /// </summary>
    internal sealed class RegistrationSet : IRegistrationSet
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
            Func<LexerState, TokenizationResult> tokenizer = (Func<LexerState, TokenizationResult>) typeof(TToken)
                .GetMethod
                (
                    "TryTokenize",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: [typeof(LexerState)],
                    modifiers: null
                )!
                .CreateDelegate(typeof(Func<LexerState, TokenizationResult>));

            _registrations.Add
            (
                new Registration(tokenizer, next, expectedTokenNames)
            );

            return this;
        }

        /// <summary>
        /// Tries the registrations in order and returns the first successful
        /// result together with its continuation.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <param name="success">The successful result, when a registration matches.</param>
        /// <param name="next">The registrations enabled after the match.</param>
        /// <param name="expectedTokenNames">The expected token names when no registration matches.</param>
        /// <returns><see langword="true"/> when a registration matches; otherwise, <see langword="false"/>.</returns>
        public bool TryTokenize(LexerState state, [NotNullWhen(true)] out TokenizationSuccess? success, [NotNullWhen(true)] out IRegistrationSet? next, [NotNullWhen(false)] out IReadOnlyList<string>? expectedTokenNames)
        {
            foreach (Registration registration in _registrations)
                if (registration.TryTokenize(state) is TokenizationSuccess result)
                {
                    success = result;
                    next = registration.Next;
                    expectedTokenNames = null;
                    return true;
                }

            success = null;
            next = null;
            expectedTokenNames = _registrations.SelectMany(static r => r.ExpectedTokenNames).ToList();
            return false;
        }

        /// <summary>
        /// Describes one tokenization attempt and the registrations enabled after
        /// it succeeds.
        /// </summary>
        private sealed record Registration
        (
            Func<LexerState, TokenizationResult> TryTokenize,
            RegistrationSet Next,
            IReadOnlyList<string> ExpectedTokenNames
        );
    }
}
