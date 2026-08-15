/********************************************************************************
* ILexerMode.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Describes the token rules enabled at a particular point during lexing.
    /// </summary>
    internal interface ILexerMode
    {
        /// <summary>
        /// Gets the distinct token names expected by this mode in ordinal order.
        /// </summary>
        IReadOnlyList<string> ExpectedTokenNames { get; }

        /// <summary>
        /// Tries the registrations in order and uses the continuation of the
        /// first successful match.
        /// </summary>
        /// <param name="state">The current lexer state.</param>
        /// <param name="tokens">The collection receiving the extracted token(s).</param>
        /// <param name="nextMode">The mode enabled after a successful match.</param>
        /// <returns><see langword="true"/> if a registration matched; otherwise, <see langword="false"/>.</returns>
        bool TryTokenize(LexerState state, IList<Token> tokens, out ILexerMode nextMode);
    }
}
