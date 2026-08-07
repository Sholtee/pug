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
        private static readonly SourceDocument?[] s_missingReferringDocuments = [null, new SourceDocument("Entry.pug")];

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

        [Test]
        public void Resolve_ShouldOpenEntryReference()
        {
            string filePath = Path.Combine(PugFilesDirectory, "Entry.pug");

            using ResolvedTemplateSource source = FileTemplateSourceResolver.Instance.Resolve(filePath);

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
                referringFilePath = Path.Combine(PugFilesDirectory, nameof(TemplateTokenReader), "Includes", "Pages", "Entry.pug"),
                referencedFilePath = Path.Combine(PugFilesDirectory, nameof(TemplateTokenReader), "Includes", "Shared", "Child.pug");

            SourceDocument referringDocument = new("Entry.pug", referringFilePath);

            using ResolvedTemplateSource source = FileTemplateSourceResolver.Instance.Resolve
            (
                Path.Combine("..", "Shared", "Child.pug"),
                referringDocument
            );

            AssertResolvedSource(source, referencedFilePath);
        }

        [TestCaseSource(nameof(s_missingReferringDocuments))]
        public void Resolve_ShouldRejectMissingReferringFilePath(SourceDocument? referringDocument)
        {
            Assert.Throws<InvalidOperationException>
            (
                () => FileTemplateSourceResolver.Instance.Resolve
                (
                    "Child.pug",
                    referringDocument
                )
            );
        }

        [Test]
        public void Resolve_ShouldPropagateFileOpenFailure()
        {
            string missingFilePath = Path.Combine(PugFilesDirectory, "Missing.pug");

            Assert.Throws<FileNotFoundException>
            (
                () => FileTemplateSourceResolver.Instance.Resolve(missingFilePath, referringDocument: null)
            );
        }
    }
}
