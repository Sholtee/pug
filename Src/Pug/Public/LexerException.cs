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
    public sealed class LexerException : Exception
    {
        /// <summary>
        /// Creates an error associated with a source document.
        /// </summary>
        /// <param name="message">The message describing the error.</param>
        /// <param name="location">The source location at which the error was detected.</param>
        /// <param name="document">The source document containing the error, if known.</param>
        public LexerException(string message, SourceLocation location, SourceDocument? document) : base(message)
        {
            Document = document;
            Location = location;
        }

        /// <summary>
        /// Gets the source document containing the error, if known.
        /// </summary>
        public SourceDocument? Document { get; }

        /// <summary>
        /// Gets the source location at which the error was detected.
        /// </summary>
        public SourceLocation Location { get; }
    }
}
