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
        /// Reads source structure between Pug statements.
        /// </summary>
        Default,

        /// <summary>
        /// Reads a regular Pug statement start.
        /// </summary>
        Statement,

        /// <summary>
        /// Reads tag shorthand, attributes, and inline tag content after a tag-like token.
        /// </summary>
        Tag,

        /// <summary>
        /// Reads a path after an include-like statement.
        /// </summary>
        Path,

        /// <summary>
        /// Reads a parenthesized attribute list.
        /// </summary>
        Attributes,

        /// <summary>
        /// Reads the start of text content after a pipe token.
        /// </summary>
        PipeText,

        /// <summary>
        /// Reads text content after a text-opening prefix.
        /// </summary>
        Text,

        /// <summary>
        /// Reads pipeless text content.
        /// </summary>
        PipelessText,

        /// <summary>
        /// Reads Pug interpolation content inside tag content.
        /// </summary>
        PugInterpolation,

        /// <summary>
        /// Reads Pug interpolation content inside pipeless text content.
        /// </summary>
        PipelessTextPugInterpolation
    }
}
