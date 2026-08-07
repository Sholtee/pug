/********************************************************************************
* ExtendsTokenProcessorTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Internals;
    using TestUtilities;

    [TestFixture]
    internal sealed class ExtendsTokenProcessorTests
    {
        #region Private
        private static string PugFilesDirectory => Path.Combine
        (
            Environment.CurrentDirectory,
            "Composition",
            "PugFiles",
            nameof(ExtendsTokenProcessor)
        );

        private static string FixtureDirectory(string fixture) => Path.Combine(PugFilesDirectory, fixture);

        private static string Process(ExtendsTokenProcessor processor, string fixture)
        {
            using ResolvedTemplateSource source = FileTemplateSourceResolver.Instance.Resolve
            (
                Path.Combine(FixtureDirectory(fixture), "entry.pug")
            );
            using StringWriter output = new() { NewLine = "\n" };

            new TemplateTokenWriter(output).Write(processor.Process(source));
            return output.ToString();
        }

        private static string ReadExpected(string fixture, string fileName) =>
            File.ReadAllText(Path.Combine(FixtureDirectory(fixture), fileName)).NormalizeLineEndings();
        #endregion

        [TestCase("PassThrough")]
        [TestCase("RootBlocks")]
        [TestCase("LayerOperations")]
        [TestCase("IndentedReplacement")]
        [TestCase("NestedReplacement")]
        [TestCase("EmptyBodies")]
        [TestCase("DerivedContent")]
        [TestCase("PreambleAndUsings")]
        [TestCase("RenderedCommentPreamble")]
        public static void Process_ShouldMatchExpectedOutput(string fixture)
        {
            ExtendsTokenProcessor processor = new(FileTemplateSourceResolver.Instance);

            Assert.That(Process(processor, fixture), Is.EqualTo(ReadExpected(fixture, "expected.pug")));
        }

        [TestCase("PreambleAndUsings", TestName = "Process_ShouldCollectUsingsSeparatedBySilentComments")]
        [TestCase("RenderedCommentPreamble", TestName = "Process_ShouldStopCollectingUsingsAfterRenderedComment")]
        public static void Process_ShouldMatchExpectedUsings(string fixture)
        {
            ExtendsTokenProcessor processor = new(FileTemplateSourceResolver.Instance);

            Process(processor, fixture);

            Assert.That
            (
                processor.Usings.Select(static @using => @using.ToFullString()),
                Is.EqualTo(File.ReadAllLines(Path.Combine(FixtureDirectory(fixture), "expected.usings.txt")))
            );
        }

        [Test]
        public static void Process_ShouldClearUsingsBeforeProcessingAnotherTemplate()
        {
            ExtendsTokenProcessor processor = new(FileTemplateSourceResolver.Instance);

            Process(processor, "PreambleAndUsings");
            Process(processor, "PassThrough");

            Assert.That(processor.Usings, Is.Empty);
        }

        [TestCase("UnknownBlock", "entry.pug", false)]
        [TestCase("RemovedNestedBlock", "entry.pug", false)]
        [TestCase("DuplicateRootBlock", "root.pug", false)]
        [TestCase("DuplicateOperation", "entry.pug", false)]
        [TestCase("DuplicateIntroducedBlock", "entry.pug", false)]
        [TestCase("InvalidExtendsHeader", "entry.pug", false)]
        [TestCase("NestedExtends", "entry.pug", false)]
        [TestCase("MissingParent", "entry.pug", true)]
        [TestCase("CircularSelf", "entry.pug", false)]
        [TestCase("CircularChain", "second.pug", false)]
        public static void Process_ShouldRejectInvalidInheritance(string fixture, string expectedDocument, bool hasInnerException)
        {
            ExtendsTokenProcessor processor = new(FileTemplateSourceResolver.Instance);

            SourceException? error = Assert.Throws<SourceException>(() => Process(processor, fixture));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error!.Message, Is.EqualTo(ReadExpected(fixture, "expected.error.txt").TrimEnd('\n')));
                    Assert.That
                    (
                        error.Document!.FilePath,
                        Is.EqualTo(Path.GetFullPath(Path.Combine(FixtureDirectory(fixture), expectedDocument)))
                    );
                    Assert.That(error.InnerException is not null, Is.EqualTo(hasInnerException));
                }
            );
        }
    }
}
