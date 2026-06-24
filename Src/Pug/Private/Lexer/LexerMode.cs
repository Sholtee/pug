/********************************************************************************
* LexerMode.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Identifies the lexer state where token extraction rules are selected.
    /// </summary>
    internal enum LexerMode
    {
        /// <summary>
        /// Reads regular Pug source text.
        /// </summary>
        Default,

        /// <summary>
        /// Reads a parenthesized attribute list.
        /// </summary>
        Attributes,

        /// <summary>
        /// Reads pipeless text content.
        /// </summary>
        PipelessText,

        /// <summary>
        /// Reads Pug interpolation content.
        /// </summary>
        PugInterpolation
    }
}
