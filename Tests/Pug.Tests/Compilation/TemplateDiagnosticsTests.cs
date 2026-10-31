/********************************************************************************
* TemplateDiagnosticsTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal static class TemplateDiagnosticsTests
    {
        [Test]
        public static void Diagnostics_ShouldPreserveReportingOrder()
        {
            Diagnostic[] expected =
            [
                new Diagnostic("TEST001", "Later warning", DiagnosticSeverity.Warning, new SourceLocation(5, 1)),
                new Diagnostic("TEST001", "Earlier information", DiagnosticSeverity.Information, new SourceLocation(1, 1))
            ];

            TemplateDiagnostics result = new([.. expected]);

            Assert.That(result.Diagnostics, Is.EqualTo(expected));
        }

        [Test]
        public static void Diagnostics_ShouldSnapshotTheSourceBag()
        {
            Diagnostic warning = new("TEST001", "Warning", DiagnosticSeverity.Warning);
            DiagnosticBag bag = [warning];
            TemplateDiagnostics result = new(bag);

            bag.Add(new Diagnostic("TEST002", "Later error", DiagnosticSeverity.Error));

            Assert.Multiple(() =>
            {
                Assert.That(result.Diagnostics, Is.EqualTo(new[] { warning }));
                Assert.That(result.IsSuccess, Is.True);
            });
        }

        [Test]
        public static void Diagnostics_ShouldPreventMutationThroughCollectionInterfaces()
        {
            Diagnostic diagnostic = new("TEST001", "Warning", DiagnosticSeverity.Warning);
            TemplateDiagnostics result = new([diagnostic]);

            if (result.Diagnostics is IList<Diagnostic> diagnostics)
                Assert.Throws<NotSupportedException>(() => diagnostics[0] = diagnostic);
            if (result.Diagnostics is System.Collections.IList untypedDiagnostics)
                Assert.Throws<NotSupportedException>(() => untypedDiagnostics[0] = diagnostic);
            if (result.Diagnostics is ICollection<Diagnostic> collection)
                Assert.Throws<NotSupportedException>(() => collection.Clear());
        }

        [TestCase(DiagnosticSeverity.Hidden, true)]
        [TestCase(DiagnosticSeverity.Information, true)]
        [TestCase(DiagnosticSeverity.Warning, true)]
        [TestCase(DiagnosticSeverity.Error, false)]
        public static void IsSuccess_ShouldDependOnErrorSeverity(DiagnosticSeverity severity, bool expected)
        {
            DiagnosticBag bag = [new Diagnostic("TEST001", "Diagnostic", severity)];

            TemplateDiagnostics result = new(bag);

            Assert.That(result.IsSuccess, Is.EqualTo(expected));
        }

        [Test]
        public static void IsSuccess_ShouldAcceptEmptyDiagnostics()
        {
            TemplateDiagnostics result = new([]);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.True);
                Assert.That(result.Diagnostics, Is.Empty);
            });
        }
    }
}
