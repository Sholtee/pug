/********************************************************************************
* DiagnosticBagTests.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
        [Test]
        public static void AddError_ShouldPreserveDiagnosticDetails()
        {
            DiagnosticBag diagnostics = [];
            SourceLocation location = new(2, 3);
            SourceDocument document = new("Page", "Page.pug");

            diagnostics.AddError(DiagnosticOrigin.Parser, DiagnosticCode.UnexpectedToken, "Unexpected token", location, document);
            Diagnostic diagnostic = diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG014"));
                    Assert.That(diagnostic.Message, Is.EqualTo("Unexpected token"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostic.Location, Is.EqualTo(location));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void ToReadOnlyList_EmptySliceShouldSupportEnumeration(bool hasEarlierDiagnostic)
        {
            DiagnosticBag diagnostics = [];

            if (hasEarlierDiagnostic)
                diagnostics.Add(new Diagnostic("TEST001", "Earlier error", DiagnosticSeverity.Error));

            Assert.That(diagnostics.ToReadOnlyList(diagnostics.Count).ToArray(), Is.Empty);
        }

        [TestCase(0, 1)]
        [TestCase(0, 8)]
        [TestCase(1, 1)]
        [TestCase(1, 8)]
        public static void ToReadOnlyList_PublishedSliceShouldRemainUnchangedAfterAppending(int start, int additionalCount)
        {
            DiagnosticBag diagnostics = [];

            Diagnostic
                first = new("TEST001", "First", DiagnosticSeverity.Warning),
                second = new("TEST001", "Second", DiagnosticSeverity.Error);

            diagnostics.AddRange(first, second);

            IReadOnlyList<Diagnostic> snapshot = diagnostics.ToReadOnlyList(start);
            Diagnostic[] expected = start is 0 ? [first, second] : [second];

            for (int index = 0; index < additionalCount; index++)
                diagnostics.Add(new Diagnostic("TEST001", "Later", DiagnosticSeverity.Error));

            Assert.That(snapshot, Is.EqualTo(expected));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(8)]
        public static void GetEnumerator_ShouldReturnDiagnosticsInInsertionOrder(int count)
        {
            Diagnostic
                warning = new("TEST001", "Warning", DiagnosticSeverity.Warning),
                error = new("TEST001", "Error", DiagnosticSeverity.Error);

            Diagnostic[] expected = Enumerable.Range(0, count).Select(index => index % 2 is 0 ? warning : error).ToArray();
            DiagnosticBag diagnostics = [.. expected];

            IEnumerable enumerable = diagnostics;
            Assert.That(enumerable.Cast<Diagnostic>(), Is.EqualTo(expected));
        }
    }
}
