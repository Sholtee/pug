/********************************************************************************
* ITextOutput.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Provides general text output operations used by tokens.
    /// </summary>
    internal interface ITextOutput
    {
        /// <summary>
        /// Gets the line terminator used by the output.
        /// </summary>
        string NewLine { get; }

        /// <summary>
        /// Writes text.
        /// </summary>
        /// <param name="value">The text to write.</param>
        void Write(string value);

        /// <summary>
        /// Writes a line terminator.
        /// </summary>
        void WriteLine();
    }
}
