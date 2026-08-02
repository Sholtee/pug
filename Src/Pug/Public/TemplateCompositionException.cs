/********************************************************************************
* TemplateCompositionException.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug
{
    /// <summary>
    /// Represents an error encountered while composing template sources.
    /// </summary>
    /// <remarks>
    /// Creates an error associated with a composed template source.
    /// </remarks>
    /// <param name="message">The message describing the error.</param>
    /// <param name="location">The source location at which the error was detected.</param>
    /// <param name="document">The source document containing the error, if known.</param>
    /// <param name="innerException">The exception causing this error, if any.</param>
    public sealed class TemplateCompositionException(string message, SourceLocation location, SourceDocument? document, Exception? innerException = null) : SourceException(message, location, document, innerException);
}
