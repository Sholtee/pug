/********************************************************************************
* TemplateDiagnostics.cs                                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Compilation
{
    /// <summary>
    /// Contains the diagnostics produced while checking a template.
    /// </summary>
    /// <example>
    /// <code>
    /// TemplateDiagnostics result = compiler.GetDiagnosticsFile&lt;PageData&gt;("pages/detail.pug");
    /// if (!result.IsSuccess)
    ///     Console.WriteLine($"Entry {result.EntryDocument?.Name} uses model {result.ModelType?.FullName}");
    /// </code>
    /// </example>
    public class TemplateDiagnostics
    {
        internal TemplateDiagnostics(DiagnosticBag diagnostics, SourceDocument? entryDocument, Type? modelType)
        {
            EntryDocument = entryDocument;
            ModelType = modelType;
            Diagnostics = diagnostics.ToReadOnlyList();
            IsSuccess = !diagnostics.HasErrors;
        }

        /// <summary>
        /// Creates a diagnostic snapshot for the specified entry document and model type.
        /// </summary>
        /// <param name="diagnostics">The diagnostics in reporting order.</param>
        /// <param name="entryDocument">The entry document, or <see langword="null"/> for anonymous input.</param>
        /// <param name="modelType">The model type used to check the template, or <see langword="null"/> if unknown.</param>
        /// <exception cref="ArgumentNullException"><paramref name="diagnostics"/> is <see langword="null"/>.</exception>
        public TemplateDiagnostics(IEnumerable<Diagnostic> diagnostics, SourceDocument? entryDocument, Type? modelType) : this
        (
            [.. diagnostics ?? throw new ArgumentNullException(nameof(diagnostics))],
            entryDocument,
            modelType
        )
        {
        }

        /// <summary>
        /// Gets the entry document for this operation, or <see langword="null"/> if none was supplied.
        /// A diagnostic in an include or layout identifies that source in <see cref="Diagnostic.Document"/>.
        /// </summary>
        public SourceDocument? EntryDocument { get; }

        /// <summary>
        /// Gets the declared model type used to check the entry, or <see langword="null"/> if none was supplied.
        /// </summary>
        public Type? ModelType { get; }

        /// <summary>
        /// Gets an immutable snapshot of the diagnostics in reporting order, including warnings on success.
        /// </summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; }

        /// <summary>
        /// Gets whether checking completed without error diagnostics. Warnings do not prevent success.
        /// </summary>
        public virtual bool IsSuccess { get; }
    }
}
