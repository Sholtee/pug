/********************************************************************************
* RegistrationSet.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Pug.Internals
{
    using TryTokenizeDelegate = Func<LexerState, IList<Token>, bool>;

    /// <summary>
    /// Defines an ordered set of token registrations that may be attempted at a
    /// particular point during tokenization.
    /// </summary>
    internal sealed class RegistrationSet : ILexerMode
    {
        #region Private
        private readonly List<Registration> _registrations = [];

        /// <summary>
        /// Caches the delegate that invokes the static <c>TryTokenize</c> method on
        /// <typeparamref name="TToken"/>.
        /// </summary>
        /// <typeparam name="TToken">The token type whose tokenizer is exposed.</typeparam>
        private static class Tokenizer<TToken> where TToken : Token
        {
            public static TryTokenizeDelegate TryTokenize { get; } = (TryTokenizeDelegate) Delegate.CreateDelegate
            (
                typeof(TryTokenizeDelegate),
                typeof(TToken).GetMethod
                (
                    "TryTokenize",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: [typeof(LexerState), typeof(IList<Token>)],
                    modifiers: null
                )!
            );
        }

        /// <summary>
        /// Describes one tokenization attempt and the registrations enabled after
        /// it succeeds.
        /// </summary>
        private sealed record Registration
        (
            TryTokenizeDelegate TryTokenize,
            ILexerMode NextMode,
            IReadOnlyList<string> ExpectedTokenNames
        );
        #endregion

        /// <inheritdoc />
        public IReadOnlyList<string> ExpectedTokenNames =>
            _registrations.SelectMany(static registration => registration.ExpectedTokenNames).ToList();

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
        /// Registers a token and configures a new registration set to enable after a successful match.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="setupNext">The action that configures the registrations enabled after a successful match.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet Register<TToken>(Action<RegistrationSet> setupNext) where TToken : Token
        {
            RegistrationSet next = new();
            setupNext(next);
            return Register<TToken>(next);
        }

        /// <summary>
        /// Registers a token with the supplied failure-diagnostic names.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="next">The registrations enabled after a successful match.</param>
        /// <param name="expectedTokenNames">The token names used in failure diagnostics.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet Register<TToken>(RegistrationSet next, IReadOnlyList<string> expectedTokenNames) where TToken : Token
        {
            _registrations.Add
            (
                new Registration(Tokenizer<TToken>.TryTokenize, next, expectedTokenNames)
            );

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
