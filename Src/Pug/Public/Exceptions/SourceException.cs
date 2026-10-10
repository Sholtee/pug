/********************************************************************************
* SourceException.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Exceptions
{
    using Properties;

    /// <summary>
    /// Represents one or more errors associated with template source locations.
    /// </summary>
    /// <example>
    /// <code>
    /// try
    /// {
    ///     compiler.CompileFile("Views/Page.pug");
    /// }
    /// catch (SourceException exception)
    /// {
    ///     foreach (SourceDiagnostic diagnostic in exception.Diagnostics)
    ///         Console.WriteLine($"{diagnostic.Document?.Name} ({diagnostic.Location}): {diagnostic.Message}");
    /// }
    /// </code>
    /// </example>
    public sealed class SourceException : Exception
    {
        private SourceException(IReadOnlyList<SourceDiagnostic> diagnostics, Exception? innerException) : base(Resources.SourceException_Message, innerException) => Diagnostics = diagnostics;

        internal SourceException
        (
            SourceDiagnosticOrigin origin,
            string message,
            SourceLocation location,
            SourceDocument? document,
            Exception? innerException = null
        ) : this
        (
            [new SourceDiagnostic(message, SourceDiagnosticSeverity.Error, location, document) { Origin = origin }],
            innerException
        )
        {
        }

        /// <summary>
        /// Creates an error associated with a source document.
        /// </summary>
        /// <param name="message">The message describing the error.</param>
        /// <param name="location">The source location at which the error was detected.</param>
        /// <param name="document">The source document containing the error, if known.</param>
        /// <param name="innerException">The exception causing this error, if any.</param>
        public SourceException(string message, SourceLocation location, SourceDocument? document, Exception? innerException = null) : this
        (
            SourceDiagnosticOrigin.Unknown,
            message,
            location,
            document,
            innerException
        )
        {
        }

        /// <summary>
        /// Creates an exception from source diagnostics.
        /// </summary>
        /// <param name="diagnostics">The source diagnostics associated with the failure.</param>
        /// <param name="innerException">The exception causing this error, if any.</param>
        /// <returns>The created exception.</returns>
        public static SourceException FromDiagnostics(IEnumerable<SourceDiagnostic> diagnostics, Exception? innerException = null) => new
        (
            [.. diagnostics],
            innerException
        );

        /// <summary>
        /// Gets the source diagnostics associated with the failure.
        /// </summary>
        public IReadOnlyList<SourceDiagnostic> Diagnostics { get; }
    }
}
