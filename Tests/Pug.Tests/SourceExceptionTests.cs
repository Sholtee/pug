/********************************************************************************
* SourceExceptionTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using NUnit.Framework;

namespace Pug.Exceptions.Tests
{
    using Properties;

    [TestFixture]
    internal static class SourceExceptionTests
    {
        [Test]
        public static void Constructor_ShouldCreateSingleErrorDiagnostic()
        {
            SourceDocument document = new("Views/Page.pug");
            SourceLocation location = new(2, 3);
            InvalidOperationException innerException = new();

            SourceException exception = new("Invalid source.", location, document, innerException);

            Assert.Multiple(() =>
            {
                Assert.That(exception.Message, Is.EqualTo(Resources.SourceException_Message));
                Assert.That(exception.InnerException, Is.SameAs(innerException));
                Assert.That(exception.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(exception.Diagnostics[0].Message, Is.EqualTo("Invalid source."));
                Assert.That(exception.Diagnostics[0].Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                Assert.That(exception.Diagnostics[0].Location, Is.EqualTo(location));
                Assert.That(exception.Diagnostics[0].Document, Is.SameAs(document));
                Assert.That(exception.Diagnostics[0].Code, Is.Null);
                Assert.That(exception.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Unknown));
            });
        }

        [Test]
        public static void FromDiagnostics_ShouldPreserveAllDiagnostics()
        {
            SourceDiagnostic[] diagnostics =
            [
                new("Be careful.", SourceDiagnosticSeverity.Warning, new SourceLocation(1, 1)) { Origin = SourceDiagnosticOrigin.Lexer },
                new("Invalid source.", SourceDiagnosticSeverity.Error, new SourceLocation(2, 3)) { Code = "PUG001", Origin = SourceDiagnosticOrigin.Parser }
            ];
            InvalidOperationException innerException = new();

            SourceException exception = SourceException.FromDiagnostics(diagnostics, innerException);

            Assert.Multiple(() =>
            {
                Assert.That(exception.Message, Is.EqualTo("Source contains errors."));
                Assert.That(exception.InnerException, Is.SameAs(innerException));
                Assert.That(exception.Diagnostics, Is.EqualTo(diagnostics));
                Assert.That(exception.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                Assert.That(exception.Diagnostics[1].Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
            });
        }

        [Test]
        public static void FromDiagnostics_ShouldPreserveDiagnosticsRegardlessOfSeverity()
        {
            SourceDiagnostic diagnostic = new("Be careful.", SourceDiagnosticSeverity.Warning, new SourceLocation(1, 1));

            SourceException exception = SourceException.FromDiagnostics([diagnostic]);

            Assert.That(exception.Diagnostics, Is.EqualTo(new[] { diagnostic }));
        }
    }
}
