/********************************************************************************
* SourceDiagnostic.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Describes a diagnostic produced while processing or compiling a template.
    /// </summary>
    /// <remarks>
    /// Value equality includes the internally assigned diagnostic origin. Diagnostics with identical
    /// public properties can be unequal when they originate from different processing stages.
    /// </remarks>
    public sealed record SourceDiagnostic
    {
        /// <summary>
        /// Gets the pipeline stage that produced this diagnostic.
        /// </summary>
        internal SourceDiagnosticOrigin Origin { get; init; }

        /// <summary>
        /// Creates a source diagnostic.
        /// </summary>
        /// <param name="message">The message describing the diagnostic.</param>
        /// <param name="severity">The severity of the diagnostic.</param>
        /// <param name="location">The template source location, or <see langword="null"/> when no template location is available.</param>
        /// <param name="document">The source document containing the diagnostic, if known.</param>
        public SourceDiagnostic(string message, SourceDiagnosticSeverity severity, SourceLocation? location = null, SourceDocument? document = null)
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
        /// Gets the template source location, or <see langword="null"/> when no template location is available.
        /// </summary>
        public SourceLocation? Location { get; }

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
