/********************************************************************************
* TemplateTokenReaderTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Internals;
    using TestUtilities;

    [TestFixture]
    internal sealed class TemplateTokenReaderTests
    {
        #region Private
        private static readonly string[]
            s_composedTagValues = ["html", "nav", "a", "footer"],
            s_repeatedTagValues = ["span", "span"],
            s_usingNames = ["System.Text", "System.Collections.Generic", "System.IO"],
            s_usingTagValues = ["span", "p"];

        private static readonly int[]
            s_indentationWidths = [2, 4],
            s_outdentWidths = [2, 0];

        private sealed class ReferenceRequest(string reference, SourceDocument? referringDocument)
        {
            public SourceDocument? ReferringDocument { get; } = referringDocument;

            public string Reference { get; } = reference;
        }

        private sealed class TrackingTextReader(string filePath) : TextReader
        {
            private readonly TextReader _source = File.OpenText(filePath);

            public bool IsDisposed { get; private set; }

            public override int Read(char[] buffer, int index, int count) => _source.Read(buffer, index, count);

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    IsDisposed = true;
                    _source.Dispose();
                }

                base.Dispose(disposing);
            }
        }

        private sealed class TrackingTemplateSourceResolver(bool omitDocumentNames = false) : ITemplateSourceResolver
        {
            private readonly Dictionary<string, Exception> _failures = new(StringComparer.Ordinal);
            private readonly Dictionary<string, List<TrackingTextReader>> _readers = new(StringComparer.Ordinal);
            private readonly List<ReferenceRequest> _referenceRequests = [];

            private ResolvedTemplateSource Open(string filePath)
            {
                string fullFilePath = Path.GetFullPath(filePath);
                TrackingTextReader reader = new(fullFilePath);

                if (!_readers.TryGetValue(fullFilePath, out List<TrackingTextReader>? readers))
                {
                    readers = [];
                    _readers.Add(fullFilePath, readers);
                }

                readers.Add(reader);
#pragma warning disable CA2000 // Ownership is transferred to the returned ResolvedTemplateSource.
                SourceReader sourceReader = new
                (
                    reader,
                    new SourceDocument(omitDocumentNames ? null! : Path.GetFileName(fullFilePath), fullFilePath)
                );
#pragma warning restore CA2000

                try
                {
                    return new ResolvedTemplateSource
                    (
                        new TemplateSourceIdentity(fullFilePath),
                        sourceReader
                    );
                }
                catch
                {
                    sourceReader.Dispose();
                    throw;
                }
            }

#pragma warning disable CA1859 // Expose request history without allowing tests to mutate it.
            public IReadOnlyList<ReferenceRequest> ReferenceRequests => _referenceRequests;
#pragma warning restore CA1859

            public void Fail(string reference, Exception exception) => _failures.Add(reference, exception);

#pragma warning disable CA1859 // Expose opened readers without allowing tests to mutate the collection.
            public IReadOnlyList<TrackingTextReader> GetReaders(string filePath) => _readers[Path.GetFullPath(filePath)];
#pragma warning restore CA1859

            public ResolvedTemplateSource Resolve(string reference) => Open(reference);

            public ResolvedTemplateSource Resolve(string reference, SourceDocument? referringDocument)
            {
                _referenceRequests.Add(new ReferenceRequest(reference, referringDocument));

                if (_failures.TryGetValue(reference, out Exception? exception))
                    throw exception;

                return Open
                (
                    Path.IsPathRooted(reference)
                        ? reference
                        : Path.Combine(Path.GetDirectoryName(referringDocument!.FilePath!)!, reference)
                );
            }
        }

        private static string PugFilesDirectory => Path.Combine(Environment.CurrentDirectory, "Composition", "PugFiles");

        private static string TemplateTokenReaderPugFilesDirectory => Path.Combine(PugFilesDirectory, nameof(TemplateTokenReader));

        private static string FixtureDirectory(string category, string fixture) => Path.Combine(TemplateTokenReaderPugFilesDirectory, category, fixture);

        private static string FixtureFile(string category, string fixture, string fileName) => Path.Combine(FixtureDirectory(category, fixture), fileName);

        private static string Process(string category, string fixture, out string[] usings)
        {
            using TemplateTokenReader reader = new(FixtureFile(category, fixture, "Entry.pug"));
            using StringWriter output = new() { NewLine = "\n" };

            new TemplateTokenWriter(output).Write(ReadAll(reader));
            usings = [.. reader.Usings.Select(static @using => @using.ToFullString())];

            return output.ToString();
        }

        private static string Process(string category, string fixture) => Process(category, fixture, out _);

        private static List<Token> ReadAll(TemplateTokenReader reader)
        {
            List<Token> result = [];

            while (reader.MoveNext())
                result.Add(reader.Current!);

            return result;
        }

        private static string ReadExpected(string category, string fixture, string fileName) =>
            File.ReadAllText(FixtureFile(category, fixture, fileName)).NormalizeLineEndings();
        #endregion

        [Test]
        public static void MoveNext_ShouldCompleteAtEntryEndOfSource()
        {
            string entryFilePath = FixtureFile("Includes", "EntryEnd", "Entry.pug");
            using TemplateTokenReader reader = new(entryFilePath);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(reader.Current, Is.Null);
                    Assert.That(reader.IsComplete, Is.False);
                    Assert.That(reader.Usings, Is.Empty);
                }
            );

            List<Token> tokens = ReadAll(reader);
            SourceDocument? document = tokens[0].Document;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                    Assert.That(tokens.Count(static token => token is EosToken), Is.EqualTo(1));
                    Assert.That(tokens.All(token => token.Document == document), Is.True);
                    Assert.That(document!.FilePath, Is.EqualTo(Path.GetFullPath(entryFilePath)));
                    Assert.That(reader.Current, Is.Null);
                    Assert.That(reader.IsComplete, Is.True);
                    Assert.That(reader.MoveNext(), Is.False);
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldInlineIncludedSourcesAtCurrentIndentation()
        {
            string
                entryFilePath = Path.Combine(TemplateTokenReaderPugFilesDirectory, "Includes", "Pages", "Entry.pug"),
                childFilePath = Path.Combine(TemplateTokenReaderPugFilesDirectory, "Includes", "Shared", "Child.pug"),
                expectedFilePath = Path.Combine(TemplateTokenReaderPugFilesDirectory, "Includes", "Pages", "Expanded.pug");

            SourceDocument
                entryDocument = new(Path.GetFileName(entryFilePath), Path.GetFullPath(entryFilePath)),
                childDocument = new(Path.GetFileName(childFilePath), Path.GetFullPath(childFilePath));

            using TemplateTokenReader reader = new(entryFilePath);

            List<Token> tokens = ReadAll(reader);
            TagToken[] tags = tokens.OfType<TagToken>().ToArray();

            using StringWriter output = new() { NewLine = "\n" };
            new TemplateTokenWriter(output).Write(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(output.ToString(), Is.EqualTo(File.ReadAllText(expectedFilePath).NormalizeLineEndings()));
                    Assert.That(tags.Select(static tag => tag.Value), Is.EqualTo(s_composedTagValues));
                    Assert.That(tags.Select(static tag => tag.Document), Is.EqualTo(new[] { entryDocument, childDocument, childDocument, entryDocument }));
                    Assert.That(tokens.OfType<IndentToken>().Select(static indent => indent.Width), Is.EqualTo(s_indentationWidths));
                    Assert.That(tokens.OfType<OutdentToken>().Select(static outdent => outdent.Width), Is.EqualTo(s_outdentWidths));
                    Assert.That(tokens.Any(static token => token is IncludeToken), Is.False);
                    Assert.That(tokens.Count(static token => token is EosToken), Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldCollectDistinctNormalizedUsings()
        {
            using TemplateTokenReader reader = new(FixtureFile("Includes", "DistinctUsings", "Entry.pug"));

            List<Token> tokens = ReadAll(reader);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(reader.Usings.Select(static @using => @using.ToFullString()), Is.EqualTo(s_usingNames));
                    Assert.That(tokens.Any(static token => token is UsingToken), Is.False);
                    Assert.That(tokens.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo(s_usingTagValues));
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldAllowSequentialIncludesOfTheSameSource()
        {
            string
                entryFilePath = FixtureFile("Includes", "SequentialIncludes", "Entry.pug"),
                sharedFilePath = FixtureFile("Includes", "SequentialIncludes", "Shared.pug");

            TrackingTemplateSourceResolver resolver = new();
            using TemplateTokenReader reader = new(entryFilePath, resolver);

            List<Token> tokens = ReadAll(reader);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo(s_repeatedTagValues));
                    Assert.That(resolver.GetReaders(sharedFilePath).Count, Is.EqualTo(2));
                    Assert.That(resolver.GetReaders(sharedFilePath).All(static source => source.IsDisposed), Is.True);
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldWrapSourceResolutionFailures()
        {
            string entryFilePath = FixtureFile("Includes", "MissingSource", "Entry.pug");
            IOException innerException = new("Source not found.");
            TrackingTemplateSourceResolver resolver = new();
            resolver.Fail("Missing.pug", innerException);

            using TemplateTokenReader reader = new(entryFilePath, resolver);

            SourceException exception = Assert.Throws<SourceException>(() => reader.MoveNext())!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Message, Is.EqualTo("Failed to resolve included template \"Missing.pug\"."));
                    Assert.That(exception.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(exception.Document!.FilePath, Is.EqualTo(Path.GetFullPath(entryFilePath)));
                    Assert.That(exception.InnerException, Is.SameAs(innerException));
                    Assert.That(resolver.ReferenceRequests, Has.Count.EqualTo(1));
                    Assert.That(resolver.ReferenceRequests[0].Reference, Is.EqualTo("Missing.pug"));
                    Assert.That(resolver.ReferenceRequests[0].ReferringDocument, Is.SameAs(exception.Document));
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldRejectCircularReferences()
        {
            string
                entryFilePath = FixtureFile("Includes", "CircularReferences", "Entry.pug"),
                childFilePath = FixtureFile("Includes", "CircularReferences", "Child.pug");

            TrackingTemplateSourceResolver resolver = new();
            using TemplateTokenReader reader = new(entryFilePath, resolver);

            SourceException exception = Assert.Throws<SourceException>(() => reader.MoveNext())!;
            IReadOnlyList<TrackingTextReader>
                entryReaders = resolver.GetReaders(entryFilePath),
                childReaders = resolver.GetReaders(childFilePath);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Message, Is.EqualTo("Circular template reference: Entry.pug -> Child.pug -> Entry.pug"));
                    Assert.That(exception.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(exception.Document!.FilePath, Is.EqualTo(Path.GetFullPath(childFilePath)));
                    Assert.That(entryReaders.Count, Is.EqualTo(2));
                    Assert.That(entryReaders[0].IsDisposed, Is.True);
                    Assert.That(entryReaders[1].IsDisposed, Is.True);
                    Assert.That(childReaders.Single().IsDisposed, Is.True);
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldDescribeUnnamedCircularReferencesByPath()
        {
            string
                entryFilePath = FixtureFile("Includes", "CircularReferences", "Entry.pug"),
                childFilePath = FixtureFile("Includes", "CircularReferences", "Child.pug");

            TrackingTemplateSourceResolver resolver = new(omitDocumentNames: true);
            using TemplateTokenReader reader = new(entryFilePath, resolver);

            SourceException exception = Assert.Throws<SourceException>(() => reader.MoveNext())!;

            Assert.That
            (
                exception.Message,
                Is.EqualTo($"Circular template reference: {Path.GetFullPath(entryFilePath)} -> {Path.GetFullPath(childFilePath)} -> {Path.GetFullPath(entryFilePath)}")
            );
        }

        [Test]
        public static void OwnedSources_ShouldBeDisposedAfterEagerComposition()
        {
            string
                entryFilePath = FixtureFile("Includes", "OwnedSources", "Entry.pug"),
                childFilePath = FixtureFile("Includes", "OwnedSources", "Child.pug");

            TrackingTemplateSourceResolver resolver = new();
            using TemplateTokenReader reader = new(entryFilePath, resolver);

            TrackingTextReader entryReader = resolver.GetReaders(entryFilePath).Single();
            Assert.That(entryReader.IsDisposed, Is.True);

            Assert.That(reader.MoveNext(), Is.True);

            TrackingTextReader childReader = resolver.GetReaders(childFilePath).Single();
            Assert.That(childReader.IsDisposed, Is.True);
        }

        [Test]
        public static void Dispose_ShouldClearCurrentAndRejectFurtherReads()
        {
            TemplateTokenReader reader = new(FixtureFile("Includes", "EntryEnd", "Entry.pug"));

            Assert.That(reader.MoveNext(), Is.True);

            reader.Dispose();
            reader.Dispose();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(reader.Current, Is.Null);
                    Assert.Throws<ObjectDisposedException>(() => reader.MoveNext());
                }
            );
        }

        [Test]
        public static void Dispose_ShouldLeaveCallerOwnedTextReaderOpen()
        {
            using TrackingTextReader source = new(FixtureFile("Includes", "EntryEnd", "Entry.pug"));

            using (TemplateTokenReader reader = new(source))
            {
                Assert.That(reader.MoveNext(), Is.True);
            }

            Assert.That(source.IsDisposed, Is.False);
        }

        [TestCase("Extends", "PassThrough")]
        [TestCase("Extends", "RootBlocks")]
        [TestCase("Extends", "LayerOperations")]
        [TestCase("Extends", "IndentedReplacement")]
        [TestCase("Extends", "NestedReplacement")]
        [TestCase("Extends", "EmptyBodies")]
        [TestCase("Extends", "DerivedContent")]
        [TestCase("Extends", "PreambleAndUsings")]
        [TestCase("Extends", "RenderedCommentPreamble")]
        [TestCase("Mixed", "IncludedExtends")]
        [TestCase("Mixed", "ExtendsIncludes")]
        public static void MoveNext_ShouldMatchExpectedPhysicalComposition(string category, string fixture)
        {
            Assert.That(Process(category, fixture), Is.EqualTo(ReadExpected(category, fixture, "Expected.pug")));
        }

        [TestCase("Extends", "PreambleAndUsings", TestName = "MoveNext_ShouldCollectUsingsSeparatedBySilentComments")]
        [TestCase("Extends", "RenderedCommentPreamble", TestName = "MoveNext_ShouldStopCollectingUsingsAfterRenderedComment")]
        [TestCase("Includes", "WhitespaceSeparatedUsings", TestName = "MoveNext_ShouldCollectUsingsSeparatedByWhitespace")]
        [TestCase("Mixed", "IncludedExtends", TestName = "MoveNext_ShouldCollectUsingsAcrossIncludeAndExtends")]
        public static void MoveNext_ShouldMatchExpectedPhysicalUsings(string category, string fixture)
        {
            Process(category, fixture, out string[] usings);

            Assert.That
            (
                usings,
                Is.EqualTo(File.ReadAllLines(Path.Combine(FixtureDirectory(category, fixture), "Expected.Usings.txt")))
            );
        }

        [Test]
        public static void Usings_ShouldBeScopedToOneReader()
        {
            Process("Extends", "PreambleAndUsings", out string[] firstUsings);
            Process("Extends", "PassThrough", out string[] secondUsings);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(firstUsings, Is.Not.Empty);
                    Assert.That(secondUsings, Is.Empty);
                }
            );
        }

        [TestCase("Extends", "UnknownBlock", "Entry.pug", false)]
        [TestCase("Extends", "RemovedNestedBlock", "Entry.pug", false)]
        [TestCase("Extends", "DuplicateRootBlock", "Root.pug", false)]
        [TestCase("Extends", "DuplicateOperation", "Entry.pug", false)]
        [TestCase("Extends", "DuplicateIntroducedBlock", "Entry.pug", false)]
        [TestCase("Extends", "InvalidExtendsHeader", "Entry.pug", false)]
        [TestCase("Extends", "NestedExtends", "Entry.pug", false)]
        [TestCase("Extends", "MissingParent", "Entry.pug", true)]
        [TestCase("Extends", "CircularSelf", "Entry.pug", false)]
        [TestCase("Extends", "CircularChain", "Second.pug", false)]
        [TestCase("Mixed", "IncludeExtendsCycle", "Child.pug", false)]
        [TestCase("Mixed", "ExtendsIncludeCycle", "Root.pug", false)]
        public static void MoveNext_ShouldRejectInvalidPhysicalComposition(string category, string fixture, string expectedDocument, bool hasInnerException)
        {
            SourceException? error = Assert.Throws<SourceException>(() => Process(category, fixture));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error!.Message, Is.EqualTo(ReadExpected(category, fixture, "Expected.Error.txt").TrimEnd('\n')));
                    Assert.That
                    (
                        error.Document!.FilePath,
                        Is.EqualTo(Path.GetFullPath(Path.Combine(FixtureDirectory(category, fixture), expectedDocument)))
                    );
                    Assert.That(error.InnerException is not null, Is.EqualTo(hasInnerException));
                }
            );
        }

        [Test]
        public static void Reset_ShouldThrowNotImplementedException()
        {
            using StreamReader source = File.OpenText(FixtureFile("Includes", "EntryEnd", "Entry.pug"));
            using TemplateTokenReader reader = new(source);

            Assert.That(reader.MoveNext(), Is.True);
            Assert.That(((IEnumerator) reader).Current, Is.SameAs(reader.Current));

            Assert.Throws<NotImplementedException>(() => ((IEnumerator) reader).Reset());
        }
    }
}
