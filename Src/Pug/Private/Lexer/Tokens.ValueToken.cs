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
    internal abstract record ValueToken<TValue> : Token
    {
        /// <summary>
        /// Gets the value captured by the token.
        /// </summary>
        public required TValue Value { get; init; }
    }

    internal abstract record ValueToken : ValueToken<string>;
}
