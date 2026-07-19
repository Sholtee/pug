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
        protected const string
            c_significantNameCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_",
            c_insignificantNameCharacters = "0123456789-",
            c_wordCharacters = c_significantNameCharacters + "0123456789",
            c_nameCharacters = c_significantNameCharacters + c_insignificantNameCharacters;

        /// <summary>
        /// Gets the value captured by the token.
        /// </summary>
        public required string Value { get; init; }
    }
}
