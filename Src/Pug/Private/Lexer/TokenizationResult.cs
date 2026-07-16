/********************************************************************************
* TokenizationResult.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Describes the outcome of a tokenization attempt.
    /// </summary>
    internal abstract record TokenizationResult;

    /// <summary>
    /// Describes a successful tokenization attempt.
    /// </summary>
    internal sealed record TokenizationSuccess : TokenizationResult
    {
        /// <summary>
        /// Creates a successful tokenization result.
        /// </summary>
        /// <param name="tokens">The extracted token(s).</param>
        public TokenizationSuccess(params IEnumerable<Token> tokens) => Tokens = tokens;

        /// <summary>
        /// Gets the extracted token(s).
        /// </summary>
        public IEnumerable<Token> Tokens { get; }

        /// <summary>
        /// Gets the registrations enabled after this match.
        /// </summary>
        public IRegistrationSet? Next { get; init; }

        public static TokenizationSuccess Empty { get; } = new TokenizationSuccess();
    }

    /// <summary>
    /// Describes a failed registration-set tokenization attempt.
    /// </summary>
    internal sealed record TokenizationFailure : TokenizationResult
    {
        /// <summary>
        /// Creates a failed tokenization result.
        /// </summary>
        /// <param name="expectedTokenNames">The expected token names.</param>
        public TokenizationFailure(IReadOnlyList<string> expectedTokenNames) => ExpectedTokenNames = expectedTokenNames;

        /// <summary>
        /// Gets the token names expected by the failed registration set.
        /// </summary>
        public IReadOnlyList<string> ExpectedTokenNames { get; }
    }
}
