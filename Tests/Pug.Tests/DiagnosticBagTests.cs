/********************************************************************************
* DiagnosticBagTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class DiagnosticBagTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public static void ToReadOnlyList_EmptySliceShouldSupportEnumeration(bool hasEarlierDiagnostic)
        {
            DiagnosticBag diagnostics = [];

            if (hasEarlierDiagnostic)
                diagnostics.Add(new SourceDiagnostic("Earlier error", SourceDiagnosticSeverity.Error));

            Assert.That(diagnostics.ToReadOnlyList(diagnostics.Count).ToArray(), Is.Empty);
        }

        [TestCase(0, 1)]
        [TestCase(0, 8)]
        [TestCase(1, 1)]
        [TestCase(1, 8)]
        public static void ToReadOnlyList_PublishedSliceShouldRemainUnchangedAfterAppending(int start, int additionalCount)
        {
            DiagnosticBag diagnostics = [];

            SourceDiagnostic
                first = new("First", SourceDiagnosticSeverity.Warning),
                second = new("Second", SourceDiagnosticSeverity.Error);

            diagnostics.AddRange(first, second);

            IReadOnlyList<SourceDiagnostic> snapshot = diagnostics.ToReadOnlyList(start);
            SourceDiagnostic[] expected = [.. snapshot];

            for (int index = 0; index < additionalCount; index++)
                diagnostics.Add(new SourceDiagnostic("Later", SourceDiagnosticSeverity.Error));

            Assert.That(snapshot, Is.EqualTo(expected));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(8)]
        public static void GetEnumerator_ShouldReturnDiagnosticsInInsertionOrder(int count)
        {
            SourceDiagnostic
                warning = new("Warning", SourceDiagnosticSeverity.Warning),
                error = new("Error", SourceDiagnosticSeverity.Error);

            SourceDiagnostic[] expected = Enumerable.Range(0, count).Select(index => index % 2 is 0 ? warning : error).ToArray();
            DiagnosticBag diagnostics = [.. expected];

            IEnumerable enumerable = diagnostics;
            Assert.That(enumerable.Cast<SourceDiagnostic>(), Is.EquivalentTo(expected));
        }
    }
}
