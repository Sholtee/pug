/********************************************************************************
* TemplateSourceTests.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    [TestFixture]
    internal sealed class TemplateSourceTests
    {
        [Test]
        public static void Constructor_ShouldKeepDiagnosticDocumentWhileNormalizingPhysicalIdentity()
        {
            SourceDocument document = new("LogicalPage.pug", Path.Combine("Templates", "Parts", "..", "Page.pug"));

            TemplateSource source = new(document);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Document, Is.SameAs(document));
                    Assert.That(source.Identity.FilePath, Is.EqualTo(Path.GetFullPath(Path.Combine("Templates", "Page.pug"))));
                    Assert.That(document.FilePath, Is.EqualTo(Path.Combine("Templates", "Parts", "..", "Page.pug")));
                }
            );
        }

        [Test]
        public static void Constructor_WithDiagnosticNameOnlyShouldNotUseNameAsFileIdentity()
        {
            SourceDocument document = new("Page.pug");

            TemplateSource source = new(document);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Document, Is.SameAs(document));
                    Assert.That(source.Identity.FilePath, Is.Null);
                }
            );
        }

        [Test]
        public static void Constructor_WithoutDocumentShouldHaveNoFileIdentity()
        {
            TemplateSource source = new(null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Document, Is.Null);
                    Assert.That(source.Identity.FilePath, Is.Null);
                }
            );
        }
    }
}
