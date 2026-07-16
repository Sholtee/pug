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
    using TokenizerDelegate = Func<LexerState, IList<Token>, bool>;

    internal interface ITokenizer
    {
        /// <summary>
        /// Gets the token names expected by this tokenizer.
        /// </summary>
        IReadOnlyList<string> ExpectedTokenNames { get; }

        /// <summary>
        /// Tries the registrations in order and uses the continuation of the
        /// first successful match.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <param name="tokens">The collection receiving the extracted token(s).</param>
        /// <param name="nextTokenizer">The tokenizer enabled after a successful match.</param>
        /// <returns><see langword="true"/> if a registration matched; otherwise, <see langword="false"/>.</returns>
        bool TryTokenize(LexerState state, IList<Token> tokens, out ITokenizer nextTokenizer);
    }

    /// <summary>
    /// Defines an ordered set of token registrations that may be attempted at a
    /// particular point during tokenization.
    /// </summary>
    internal sealed class RegistrationSet : ITokenizer
    {
        private readonly List<Registration> _registrations = [];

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
        /// Registers a token with the supplied failure-diagnostic names.
        /// </summary>
        /// <typeparam name="TToken">The token type to register.</typeparam>
        /// <param name="next">The registrations enabled after a successful match.</param>
        /// <param name="expectedTokenNames">The token names used in failure diagnostics.</param>
        /// <returns>This registration set.</returns>
        public RegistrationSet Register<TToken>(RegistrationSet next, IReadOnlyList<string> expectedTokenNames) where TToken : Token
        {
            TokenizerDelegate tokenizer = (TokenizerDelegate) typeof(TToken)
                .GetMethod
                (
                    "TryTokenize",
                    BindingFlags.Public | BindingFlags.Static,
                    binder: null,
                    types: [typeof(LexerState), typeof(IList<Token>)],
                    modifiers: null
                )!
                .CreateDelegate(typeof(TokenizerDelegate));

            _registrations.Add
            (
                new Registration(tokenizer, next, expectedTokenNames)
            );

            return this;
        }

        /// <summary>
        /// Tries the registrations in order and uses the continuation of the
        /// first successful match.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <param name="tokens">The collection receiving the extracted token(s).</param>
        /// <param name="nextTokenizer">The tokenizer enabled after a successful match.</param>
        /// <returns><see langword="true"/> if a registration matched; otherwise, <see langword="false"/>.</returns>
        public bool TryTokenize(LexerState state, IList<Token> tokens, out ITokenizer nextTokenizer)
        {
            foreach (Registration registration in _registrations)
            {
                if (!registration.TryTokenize(state, tokens))
                    continue;

                nextTokenizer = registration.NextTokenizer;
                return true;
            }

            nextTokenizer = null!;
            return false;
        }

        /// <summary>
        /// Describes one tokenization attempt and the registrations enabled after
        /// it succeeds.
        /// </summary>
        private sealed record Registration
        (
            TokenizerDelegate TryTokenize,
            ITokenizer NextTokenizer,
            IReadOnlyList<string> ExpectedTokenNames
        );
    }
}
