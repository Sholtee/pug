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
        /// Reads a parenthesized attribute list.
        /// </summary>
        Attributes,

        /// <summary>
        /// Reads text content after a text-opening prefix.
        /// </summary>
        Text,

        /// <summary>
        /// Reads indentation-delimited text content after a dot token.
        /// </summary>
        PipelessText
    }
}
