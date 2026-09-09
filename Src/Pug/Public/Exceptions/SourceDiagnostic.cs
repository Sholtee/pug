/********************************************************************************
* SourceDiagnostic.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Exceptions
{
    /// <summary>
    /// Describes a diagnostic associated with a template source location.
    /// </summary>
    public sealed record SourceDiagnostic
    {
        /// <summary>
        /// Creates a source diagnostic.
        /// </summary>
        /// <param name="message">The message describing the diagnostic.</param>
        /// <param name="severity">The severity of the diagnostic.</param>
        /// <param name="location">The source location associated with the diagnostic.</param>
        /// <param name="document">The source document containing the diagnostic, if known.</param>
        public SourceDiagnostic(string message, SourceDiagnosticSeverity severity, SourceLocation location, SourceDocument? document = null)
        {
            Message = message;
            Severity = severity;
            Location = location;
            Document = document;
        }

        /// <summary>
        /// Gets the message describing the diagnostic.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Gets the severity of the diagnostic.
        /// </summary>
        public SourceDiagnosticSeverity Severity { get; }

        /// <summary>
        /// Gets the source location associated with the diagnostic.
        /// </summary>
        public SourceLocation Location { get; }

        /// <summary>
        /// Gets the source document containing the diagnostic, if known.
        /// </summary>
        public SourceDocument? Document { get; }

        /// <summary>
        /// Gets the optional diagnostic code.
        /// </summary>
        public string? Code { get; init; }
    }
}
