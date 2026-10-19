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
    internal sealed class DiagnosticBag: IEnumerable<SourceDiagnostic>
    {
        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private SourceDiagnostic[] _diagnostics = new SourceDiagnostic[4];

        public int Count { get; private set; }

        public int ErrorCount { get; private set; }

        public bool HasErrors => ErrorCount > 0;

        public void Add(SourceDiagnostic diagnostic)
        {
            if (Count == _diagnostics.Length)
                Array.Resize(ref _diagnostics, checked(_diagnostics.Length * 2));

            _diagnostics[Count++] = diagnostic;

            if (diagnostic.Severity is SourceDiagnosticSeverity.Error)
                ErrorCount++;
        }

        public IReadOnlyList<SourceDiagnostic> ToReadOnlyList(int start = 0)
        {
            int count = Count - start;

            if (count is 0)
                return [];

            return new ArraySegment<SourceDiagnostic>(_diagnostics, start, count);
        }

        public IEnumerator<SourceDiagnostic> GetEnumerator() => ToReadOnlyList().GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal static class DiagnosticBagExtensions
    {
        extension(DiagnosticBag self)
        {
            public void AddRange(params IEnumerable<SourceDiagnostic> diagnostics)
            {
                foreach (SourceDiagnostic diagnostic in diagnostics)
                    self.Add(diagnostic);
            }

            public void AddError(SourceDiagnosticOrigin origin, string message, SourceLocation? location = null, SourceDocument? document = null) => self.Add
            (
                new SourceDiagnostic(message, SourceDiagnosticSeverity.Error, location, document) { Origin = origin }
            );
        }
    }
}
