/********************************************************************************
* LexerException.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug
{
    /// <summary>
    /// Represents an error detected while lexing a Pug source document.
    /// </summary>
    /// <param name="message">The message describing the error.</param>
    /// <param name="location">The source location at which the error was detected.</param>
    public sealed class LexerException(string message, SourceLocation location) : Exception(message)
    {
        /// <summary>
        /// Gets the source location at which the error was detected.
        /// </summary>
        public SourceLocation Location { get; } = location;
    }
}
