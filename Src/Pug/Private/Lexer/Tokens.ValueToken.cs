/********************************************************************************
* Tokens.ValueToken.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Base type for lexer tokens that carry a typed value.
    /// </summary>
    internal abstract record ValueToken : Token
    {
        /// <summary>
        /// Gets the value captured by the token.
        /// </summary>
        public required string Value { get; init; }
    }
}
