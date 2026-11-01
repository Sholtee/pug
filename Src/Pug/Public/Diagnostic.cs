/********************************************************************************
* Diagnostic.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Describes a diagnostic produced while processing or compiling a template.
    /// </summary>
    public sealed record Diagnostic
    {
        /// <summary>
        /// Gets the pipeline stage that produced this diagnostic.
        /// </summary>
        internal DiagnosticOrigin Origin { get; init; }

        /// <summary>
        /// Creates a diagnostic.
        /// </summary>
        internal Diagnostic
        (
            string code,
            string message,
            DiagnosticSeverity severity,
            SourceLocation? location = null,
            SourceDocument? document = null
        )
        {
            Code = code;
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
        public DiagnosticSeverity Severity { get; }

        /// <summary>
        /// Gets the template source location, or <see langword="null"/> when no template location is available.
        /// </summary>
        public SourceLocation? Location { get; }

        /// <summary>
        /// Gets the source document containing the diagnostic, if known.
        /// </summary>
        public SourceDocument? Document { get; }

        /// <summary>
        /// Gets the diagnostic identifier. Pug diagnostics use <c>PUGxxx</c> identifiers;
        /// embedded C# syntax and compilation diagnostics retain their Roslyn identifiers,
        /// such as <c>CS1733</c> or <c>CS0103</c>.
        /// Template diagnostic identifiers are preserved across runtime compilation,
        /// diagnostic queries, and source generation.
        /// </summary>
        /// <seealso href="https://sholtee.github.io/pug/docs/Pug/diagnostics.html#diagnostic-codes">Diagnostic codes and examples</seealso>
        public string Code { get; }
    }
}
