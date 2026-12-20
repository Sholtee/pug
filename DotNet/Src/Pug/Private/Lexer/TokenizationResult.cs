/********************************************************************************
* TokenizationResult.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Describes the outcome of a token recognition attempt independently of accumulated diagnostics.
    /// </summary>
    internal enum TokenizationResult : byte
    {
        /// <summary>
        /// The rule did not match and left the input and token output unchanged without reporting an error.
        /// </summary>
        NoMatch,

        /// <summary>
        /// The rule matched and its output and registered next mode can be accepted, even when the recognized source contains errors.
        /// </summary>
        Matched,

        /// <summary>
        /// The rule reported an error requiring recovery without trying another rule.
        /// </summary>
        Error
    }
}
