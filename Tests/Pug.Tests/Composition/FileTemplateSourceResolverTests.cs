/********************************************************************************
* FileTemplateSourceResolverTests.cs                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class FileTemplateSourceResolverTests
    {
        #region Private
        private static readonly SourceDocument?[] s_missingReferringDocuments = [null, new SourceDocument("entry.pug")];

        private static string PugFilesDirectory => Path.Combine(Environment.CurrentDirectory, "Composition", "PugFiles");

        private static void AssertResolvedSource(ResolvedTemplateSource source, string expectedFilePath)
        {
            string
                fullFilePath = Path.GetFullPath(expectedFilePath),
                expectedContent = File.ReadAllText(expectedFilePath);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Identity.FilePath, Is.EqualTo(fullFilePath));
                    Assert.That(source.Reader.Document, Is.EqualTo(new SourceDocument(Path.GetFileName(fullFilePath), fullFilePath)));
                    Assert.That(source.Reader.Read(0, expectedContent.Length).ToString(), Is.EqualTo(expectedContent));
                    Assert.That(source.Reader.Peek(expectedContent.Length), Is.EqualTo(-1));
                }
            );
        }
        #endregion

        [TestCase(null)]
        [TestCase("")]
        public void ResolveMethods_ShouldRejectMissingReference(string? reference)
        {
            ITemplateSourceResolver resolver = FileTemplateSourceResolver.Instance;

            ArgumentException entryException = Assert.Throws<ArgumentException>(() => resolver.ResolveEntry(reference!))!;
            ArgumentException includeException = Assert.Throws<ArgumentException>(() => resolver.Resolve(reference!, referringDocument: null))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(entryException.ParamName, Is.EqualTo("reference"));
                    Assert.That(includeException.ParamName, Is.EqualTo("reference"));
                }
            );
        }

        [Test]
        public void ResolveEntry_ShouldOpenReferencedFile()
        {
            string filePath = Path.Combine(PugFilesDirectory, "Entry.pug");

            using ResolvedTemplateSource source = FileTemplateSourceResolver.Instance.ResolveEntry(filePath);

            AssertResolvedSource(source, filePath);
        }

        [Test]
        public void Resolve_ShouldOpenRootedReferenceWithoutReferringDocument()
        {
            string filePath = Path.Combine(PugFilesDirectory, "Shared.pug");

            using ResolvedTemplateSource source = FileTemplateSourceResolver.Instance.Resolve(filePath, referringDocument: null);

            AssertResolvedSource(source, filePath);
        }

        [Test]
        public void Resolve_ShouldResolveRelativeReferenceFromReferringDocument()
        {
            string
                referringFilePath = Path.Combine(PugFilesDirectory, "Pages", "Entry.pug"),
                referencedFilePath = Path.Combine(PugFilesDirectory, "Shared", "Child.pug");

            SourceDocument referringDocument = new("entry.pug", referringFilePath);

            using ResolvedTemplateSource source = FileTemplateSourceResolver.Instance.Resolve
            (
                Path.Combine("..", "Shared", "Child.pug"),
                referringDocument
            );

            AssertResolvedSource(source, referencedFilePath);
        }

        [TestCaseSource(nameof(s_missingReferringDocuments))]
        public void Resolve_ShouldWrapMissingReferringFilePath(SourceDocument? referringDocument)
        {
            TemplateSourceResolutionException exception = Assert.Throws<TemplateSourceResolutionException>
            (
                () => FileTemplateSourceResolver.Instance.Resolve
                (
                    "child.pug",
                    referringDocument
                )
            )!;

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void Resolve_ShouldWrapFileOpenFailure()
        {
            string missingFilePath = Path.Combine(PugFilesDirectory, "Missing.pug");

            TemplateSourceResolutionException exception = Assert.Throws<TemplateSourceResolutionException>
            (
                () => FileTemplateSourceResolver.Instance.Resolve(missingFilePath, referringDocument: null)
            )!;

            Assert.That(exception.InnerException, Is.TypeOf<FileNotFoundException>());
        }
    }
}
