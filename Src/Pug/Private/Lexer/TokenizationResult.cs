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
    internal abstract class TokenizationResult;

    /// <summary>
    /// Describes a successful tokenization attempt.
    /// </summary>
    /// <param name="tokens">The extracted token(s).</param>
    internal sealed class TokenizationSuccess(params IEnumerable<Token> tokens) : TokenizationResult
    {
        public IEnumerable<Token> Tokens { get; } = tokens;

        public static TokenizationSuccess Empty { get; } = new TokenizationSuccess();
    }

    /// <summary>
    /// Describes a failed tokenization attempt.
    /// </summary>
    internal sealed class TokenizationFailure : TokenizationResult
    {
        private TokenizationFailure() { }

        public static TokenizationFailure Instance { get; } = new();
    }
}
