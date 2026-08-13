/********************************************************************************
* ITextOutput.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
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
