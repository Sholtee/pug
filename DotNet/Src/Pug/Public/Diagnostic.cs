/********************************************************************************
* Diagnostic.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug
{
    /// <summary>
    /// Describes a diagnostic produced while processing or compiling a template.
    /// </summary>
    /// <param name="Code">
    /// The diagnostic identifier. Use <see cref="DiagnosticCode"/> and <c>ToCode()</c> to compare Pug.NET diagnostic identifiers.
    /// Embedded C# diagnostics retain their Roslyn codes across compilation, diagnostic queries, and source generation.
    /// </param>
    /// <param name="Message">The message describing the diagnostic.</param>
    /// <param name="Severity">The severity of the diagnostic.</param>
    /// <param name="Location">The template source location, if known.</param>
    /// <param name="Document">The source document containing the diagnostic, if known.</param>
    /// <seealso href="https://sholtee.github.io/pug/docs/Pug/diagnostics.html#diagnostic-codes">Diagnostic codes and examples</seealso>
    public sealed record Diagnostic
    (
        string Code,
        string Message,
        DiagnosticSeverity Severity,
        SourceLocation? Location = null,
        SourceDocument? Document = null
    )
    {
        /// <summary>
        /// Gets the pipeline stage that produced this diagnostic.
        /// </summary>
        internal DiagnosticOrigin Origin { get; init; }
    }
}
