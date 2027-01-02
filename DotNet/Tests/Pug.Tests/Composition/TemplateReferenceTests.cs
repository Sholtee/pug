/********************************************************************************
* TemplateReferenceTests.cs                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    [TestFixture]
    internal sealed class TemplateReferenceTests
    {
        [Test]
        public static void Constructor_ShouldKeepDiagnosticDocumentWhileNormalizingPhysicalIdentity()
        {
            SourceDocument document = new("LogicalPage.pug", Path.Combine("Templates", "Parts", "..", "Page.pug"));

            TemplateReference source = new(document);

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

            TemplateReference source = new(document);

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
            TemplateReference source = new(null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Document, Is.Null);
                    Assert.That(source.Identity.FilePath, Is.Null);
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Constructor_ShouldRetainLiteralMode(bool isLiteral)
        {
            TemplateReference reference = new(new SourceDocument("Page.pug", "Page.pug"), isLiteral);

            Assert.That(reference.IsLiteral, Is.EqualTo(isLiteral));
        }

        [Test]
        public static void Equals_EquivalentPathsShouldIgnoreDiagnosticNameAndHaveEqualHashes()
        {
            TemplateReference
                first = new(new SourceDocument("First", Path.Combine("Templates", ".", "Page.pug"))),
                second = new(new SourceDocument("Second", Path.GetFullPath(Path.Combine("Templates", "Page.pug"))));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first.Equals(second), Is.True);
                    Assert.That(first.Equals((object) second), Is.True);
                    Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
                }
            );
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Page.pug")]
        public static void Equals_ShouldKeepLiteralAndTemplateModesDistinct(string? path)
        {
            SourceDocument document = new("Page.pug", path);
            TemplateReference
                template = new(document),
                literal = new(document, isLiteral: true);
            HashSet<TemplateReference> dependencies = [template, literal];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Equals(literal), Is.False);
                    Assert.That(literal.Equals(template), Is.False);
                    Assert.That(dependencies, Has.Count.EqualTo(2));
                }
            );
        }

        [Test]
        public static void Equals_DifferentPathsShouldNotMatch()
        {
            TemplateReference
                first = new(new SourceDocument("Page", "First.pug")),
                second = new(new SourceDocument("Page", "Second.pug"));

            Assert.That(first.Equals(second), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Equals_ShouldIgnoreDiagnosticDocumentsForPathlessReferences(bool isLiteral)
        {
            TemplateReference
                first = new
                (
                    new SourceDocument("First"),
                    isLiteral
                ),
                second = new
                (
                    new SourceDocument("Second", ""),
                    isLiteral
                ),
                withoutDocument = isLiteral ? new TemplateReference(null, isLiteral: true) : default;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first.Equals(first), Is.True);
                    Assert.That(first.Equals(second), Is.True);
                    Assert.That(second.Equals(first), Is.True);
                    Assert.That(first.Equals((object) second), Is.True);
                    Assert.That(second.Equals(withoutDocument), Is.True);
                    Assert.That(withoutDocument.Equals(first), Is.True);
                    Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
                    Assert.That(second.GetHashCode(), Is.EqualTo(withoutDocument.GetHashCode()));
                }
            );
        }

        [TestCase(null)]
        [TestCase("Page.pug")]
        public static void Equals_UnrelatedObjectsShouldNotMatch(object? other)
        {
            TemplateReference reference = new(new SourceDocument("Page.pug", "Page.pug"));

            Assert.That(reference.Equals(other), Is.False);
        }
    }
}
