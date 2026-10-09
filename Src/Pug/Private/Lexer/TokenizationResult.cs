/********************************************************************************
* TokenizationResult.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Describes the outcome of a token recognition attempt independently of accumulated diagnostics.
    /// </summary>
    internal enum TokenizationResult: byte
    {
        /// <summary>
        /// The rule did not match and left the input and token output unchanged without reporting an error.
        /// </summary>
        NoMatch,

        /// <summary>
        /// The rule matched and its output can be accepted.
        /// </summary>
        Matched,

        /// <summary>
        /// The rule reported an error and tokenization must stop without trying another rule.
        /// </summary>
        Error
    }
}
