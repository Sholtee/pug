/********************************************************************************
* Tokens.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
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
        public required SourceLocation Start { get; init; }

        /// <summary>
        /// Gets the exclusive source location where the token ends.
        /// </summary>
        public required SourceLocation End { get; init; }
    }
}
