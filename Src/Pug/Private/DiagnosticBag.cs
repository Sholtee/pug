/********************************************************************************
* DiagnosticBag.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

namespace Pug
{
    /// <summary>
    /// Collects diagnostics for one operation and publishes fixed read-only ranges.
    /// </summary>
    /// <remarks>
    /// Storage is append-only: published entries must never be overwritten or cleared.
    /// Growing the buffer preserves ranges that still reference the previous array.
    /// </remarks>
    internal sealed class DiagnosticBag : IEnumerable<Diagnostic>
    {
        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private Diagnostic[] _diagnostics = new Diagnostic[4];

        /// <summary>
        /// Gets the total number of diagnostics, regardless of severity.
        /// </summary>
        public int Count { get; private set; }

        /// <summary>
        /// Gets the number of diagnostics with <see cref="DiagnosticSeverity.Error"/> severity.
        /// </summary>
        public int ErrorCount { get; private set; }

        /// <summary>
        /// Gets whether the bag contains at least one error diagnostic.
        /// </summary>
        public bool HasErrors => ErrorCount > 0;

        /// <summary>
        /// Appends a diagnostic and updates the total and error counts.
        /// </summary>
        public void Add(Diagnostic diagnostic)
        {
            if (Count == _diagnostics.Length)
                Array.Resize(ref _diagnostics, checked(_diagnostics.Length * 2));

            _diagnostics[Count++] = diagnostic;

            if (diagnostic.Severity is DiagnosticSeverity.Error)
                ErrorCount++;
        }

        /// <summary>
        /// Publishes a fixed read-only range of diagnostics in insertion order without copying them.
        /// </summary>
        /// <param name="start">The first diagnostic's index, from zero through <see cref="Count"/> inclusive.</param>
        /// <returns>The diagnostics from <paramref name="start"/> to the current end of the bag, or an empty list if none remain.</returns>
        /// <remarks>
        /// Later additions do not extend the returned range, which remains valid when the bag grows.
        /// </remarks>
        public IReadOnlyList<Diagnostic> ToReadOnlyList(int start = 0)
        {
            int count = Count - start;

            return count is 0
                // [] would infer ArraySegment<Diagnostic> from the other branch;
                // the resulting default segment has a null backing array and throws when enumerated.
                ? Array.Empty<Diagnostic>()
                : new ArraySegment<Diagnostic>(_diagnostics, start, count);
        }

        /// <summary>
        /// Enumerates the diagnostics present when this method is called, in insertion order.
        /// </summary>
        /// <returns>An enumerator over a fixed range that excludes later additions.</returns>
        public IEnumerator<Diagnostic> GetEnumerator() => ToReadOnlyList().GetEnumerator();

        /// <inheritdoc/>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// Provides helpers for appending diagnostic sequences and creating error diagnostics.
    /// </summary>
    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            /// <summary>
            /// Appends diagnostics in enumeration order, updating the bag's counts for each entry.
            /// </summary>
            /// <param name="diagnostics">The diagnostics to append.</param>
            public void AddRange(params IEnumerable<Diagnostic> diagnostics)
            {
                foreach (Diagnostic diagnostic in diagnostics)
                    self.Add(diagnostic);
            }

            /// <summary>
            /// Creates and appends an error diagnostic with its origin and optional source context.
            /// </summary>
            public void AddError
            (
                DiagnosticOrigin origin,
                DiagnosticCode code,
                string message,
                SourceLocation? location = null,
                SourceDocument? document = null
            ) => self.Add
            (
                new Diagnostic
                (
                    code.ToCode(),
                    message,
                    DiagnosticSeverity.Error,
                    location,
                    document
                )
                {
                    Origin = origin
                }
            );
        }
    }
}
