/********************************************************************************
* SourceException.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Exceptions
{
    /// <summary>
    /// Represents an error associated with a template source location.
    /// </summary>
    /// <remarks>
    /// Creates an error associated with a source document.
    /// </remarks>
    /// <param name="message">The message describing the error.</param>
    /// <param name="location">The source location at which the error was detected.</param>
    /// <param name="document">The source document containing the error, if known.</param>
    /// <param name="innerException">The exception causing this error, if any.</param>
    public sealed class SourceException(string message, SourceLocation location, SourceDocument? document, Exception? innerException = null) : Exception(message, innerException)
    {
        /// <summary>
        /// Gets the source document containing the error, if known.
        /// </summary>
        public SourceDocument? Document { get; } = document;

        /// <summary>
        /// Gets the source location at which the error was detected.
        /// </summary>
        public SourceLocation Location { get; } = location;
    }
}
