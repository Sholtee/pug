/********************************************************************************
* Tokens.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Base type for tokens emitted by the Pug lexer.
    /// </summary>
    internal abstract record Token
    {
        /// <summary>
        /// Gets the inclusive source location where the token begins.
        /// </summary>
        public required Location Start { get; init; }

        /// <summary>
        /// Gets the exclusive source location where the token ends.
        /// </summary>
        public required Location End { get; init; }

        protected static bool TryTokenizePlaceholder(SourceReader source, IList<Token> tokens)
        {
            _ = source;
            _ = tokens;

            return false;
        }
    }
}
