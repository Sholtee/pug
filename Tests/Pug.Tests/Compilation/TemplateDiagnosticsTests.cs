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
        public static void Diagnostics_ShouldKeepAnImmutableOrderedSnapshot()
        {
            SourceDiagnostic[] expected =
            [
                new("Later warning", SourceDiagnosticSeverity.Warning, new SourceLocation(5, 1)),
                new("Earlier information", SourceDiagnosticSeverity.Information, new SourceLocation(1, 1))
            ];
            DiagnosticBag bag = [.. expected];

            TemplateDiagnostics result = new(bag);
            bag.Add(new SourceDiagnostic("Another error", SourceDiagnosticSeverity.Error));

            Assert.Multiple(() =>
            {
                Assert.That(result.Diagnostics, Is.EqualTo(expected));
                Assert.That(result.IsSuccess, Is.True);
            });
            if (result.Diagnostics is IList<SourceDiagnostic> diagnostics)
                Assert.Throws<NotSupportedException>(() => diagnostics[0] = expected[1]);
            if (result.Diagnostics is System.Collections.IList untypedDiagnostics)
                Assert.Throws<NotSupportedException>(() => untypedDiagnostics[0] = expected[1]);
            if (result.Diagnostics is ICollection<SourceDiagnostic> collection)
                Assert.Throws<NotSupportedException>(() => collection.Clear());
        }

        [TestCase(SourceDiagnosticSeverity.Hidden, true)]
        [TestCase(SourceDiagnosticSeverity.Information, true)]
        [TestCase(SourceDiagnosticSeverity.Warning, true)]
        [TestCase(SourceDiagnosticSeverity.Error, false)]
        public static void IsSuccess_ShouldDependOnErrorSeverity(SourceDiagnosticSeverity severity, bool expected)
        {
            DiagnosticBag bag = new();
            bag.Add(new SourceDiagnostic("Diagnostic", severity));

            TemplateDiagnostics result = new(bag);

            Assert.That(result.IsSuccess, Is.EqualTo(expected));
        }

        [Test]
        public static void IsSuccess_ShouldAcceptEmptyDiagnostics()
        {
            TemplateDiagnostics result = new(new DiagnosticBag());

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.True);
                Assert.That(result.Diagnostics, Is.Empty);
            });
        }
    }
}