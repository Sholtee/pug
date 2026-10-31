/********************************************************************************
* DiagnosticTests.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class DiagnosticTests
    {
        [Test]
        public static void Constructor_ShouldNotBePublic()
        {
            Assert.That(typeof(Diagnostic).GetConstructors(), Is.Empty);
        }

        [TestCase("PUG006")]
        [TestCase("CS0103")]
        public static void Constructor_ShouldPreserveCode(string code)
        {
            Diagnostic diagnostic = new(code, "Message", DiagnosticSeverity.Error);

            Assert.That(diagnostic.Code, Is.EqualTo(code));
        }

        [Test]
        public static void Constructor_ShouldPreserveDiagnosticDetails()
        {
            SourceLocation location = new(2, 3);
            SourceDocument document = new("Page", "Page.pug");
            Diagnostic diagnostic = new("PUG006", "Message", DiagnosticSeverity.Warning, location, document)
            {
                Origin = DiagnosticOrigin.Composition
            };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Message, Is.EqualTo("Message"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Warning));
                    Assert.That(diagnostic.Location, Is.EqualTo(location));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                }
            );
        }

        [Test]
        public static void Constructor_ShouldAllowMissingSource()
        {
            Diagnostic diagnostic = new("PUG006", "Message", DiagnosticSeverity.Error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Location, Is.Null);
                    Assert.That(diagnostic.Document, Is.Null);
                }
            );
        }
    }
}
