/********************************************************************************
* ITemplateOutput.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Provides the output operations used by tokens to write a canonical Pug template.
    /// </summary>
    internal interface ITemplateOutput
    {
        /// <summary>
        /// Gets the line terminator used by the output.
        /// </summary>
        string NewLine { get; }

        /// <summary>
        /// Begins a pipeless text block.
        /// </summary>
        void BeginPipelessText();

        /// <summary>
        /// Begins an interpolated text value.
        /// </summary>
        void BeginTextInterpolation();

        /// <summary>
        /// Completes the output.
        /// </summary>
        void Complete();

        /// <summary>
        /// Writes inline content.
        /// </summary>
        /// <param name="value">The content to write.</param>
        void WriteInline(string value);

        /// <summary>
        /// Applies the indentation width represented by a layout token.
        /// </summary>
        /// <param name="width">The indentation width.</param>
        void WriteLayout(int width);

        /// <summary>
        /// Writes a line break.
        /// </summary>
        void WriteLineBreak();

        /// <summary>
        /// Writes multiline content at the current indentation level.
        /// </summary>
        /// <param name="value">The content to write.</param>
        void WriteMultiline(string value);

        /// <summary>
        /// Writes multiline content at the nested indentation level.
        /// </summary>
        /// <param name="value">The content to write.</param>
        void WriteNestedMultiline(string value);

        /// <summary>
        /// Writes a newline token and resets the text state.
        /// </summary>
        void WriteNewline();
    }
}
