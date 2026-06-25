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
    /// <param name="Token">The extracted token.</param>
    /// <param name="Mode">The lexer mode after the token was extracted.</param>
    internal sealed record TokenizationSuccess(Token Token, LexerMode Mode) : TokenizationResult;

    /// <summary>
    /// Describes a failed tokenization attempt.
    /// </summary>
    /// <param name="Expected">The token kinds that were legal when tokenization failed.</param>
    internal sealed record TokenizationFailure(IReadOnlyList<TokenKind> Expected) : TokenizationResult;
}
