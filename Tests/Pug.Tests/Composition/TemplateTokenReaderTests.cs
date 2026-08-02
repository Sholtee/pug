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

    [TestFixture]
    internal sealed class TemplateTokenReaderTests
    {
        #region Private
        private static readonly string[]
            s_composedTagValues = ["html", "nav", "a", "footer"],
            s_repeatedTagValues = ["span", "span"],
            s_usingNames = ["System.Text", "System.Collections.Generic", "System.IO"],
            s_usingTagValues = ["span", "p"];

        private static readonly int[] s_indentationWidths = [2, 4];

        private sealed class IncludeRequest(string reference, SourceDocument? referringDocument)
        {
            public SourceDocument? ReferringDocument { get; } = referringDocument;

            public string Reference { get; } = reference;
        }

        private sealed class SourceDefinition(string content, SourceDocument document)
        {
            public string Content { get; } = content;

            public SourceDocument Document { get; } = document;
        }

        private sealed class TrackingTextReader(string source) : StringReader(source)
        {
            public bool IsDisposed { get; private set; }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    IsDisposed = true;

                base.Dispose(disposing);
            }
        }

        private sealed class TestTemplateSourceResolver : ITemplateSourceResolver
        {
            private readonly Dictionary<string, SourceDefinition> _definitions = new(StringComparer.Ordinal);
            private readonly Dictionary<string, Exception> _failures = new(StringComparer.Ordinal);
            private readonly Dictionary<string, List<TrackingTextReader>> _readers = new(StringComparer.Ordinal);
            private readonly List<string> _entryRequests = [];
            private readonly List<IncludeRequest> _includeRequests = [];

            private ResolvedTemplateSource Open(string reference)
            {
                SourceDefinition definition = _definitions[reference];
                TrackingTextReader reader = new(definition.Content);

                if (!_readers.TryGetValue(reference, out List<TrackingTextReader>? readers))
                {
                    readers = [];
                    _readers.Add(reference, readers);
                }

                readers.Add(reader);
#pragma warning disable CA2000 // Ownership is transferred to the returned ResolvedTemplateSource.
                SourceReader sourceReader = new(reader, definition.Document);
#pragma warning restore CA2000

                try
                {
                    return new ResolvedTemplateSource
                    (
                        TemplateSourceIdentity.FromDocument(definition.Document),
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
            public IReadOnlyList<string> EntryRequests => _entryRequests;

            public IReadOnlyList<IncludeRequest> IncludeRequests => _includeRequests;
#pragma warning restore CA1859

            public TestTemplateSourceResolver Add(string reference, string content, SourceDocument document)
            {
                _definitions.Add(reference, new SourceDefinition(content, document));
                return this;
            }

            public void Fail(string reference, Exception exception) => _failures.Add(reference, exception);

#pragma warning disable CA1859 // Expose opened readers without allowing tests to mutate the collection.
            public IReadOnlyList<TrackingTextReader> GetReaders(string reference) => _readers[reference];
#pragma warning restore CA1859

            public ResolvedTemplateSource ResolveEntry(string reference)
            {
                _entryRequests.Add(reference);
                return Open(reference);
            }

            public ResolvedTemplateSource Resolve(string reference, SourceDocument? referringDocument)
            {
                _includeRequests.Add(new IncludeRequest(reference, referringDocument));

                if (_failures.TryGetValue(reference, out Exception? exception))
                    throw new TemplateSourceResolutionException(exception);

                return Open(reference);
            }
        }

        private static SourceDocument CreateDocument(string name) => new(name, Path.Combine("Templates", name));

        private static List<Token> ReadAll(TemplateTokenReader reader)
        {
            List<Token> result = [];

            while (reader.MoveNext())
                result.Add(reader.Current!);

            return result;
        }
        #endregion

        [Test]
        public static void MoveNext_ShouldCompleteAtEntryEndOfSource()
        {
            SourceDocument document = CreateDocument("entry.pug");
            using StringReader source = new("p Hello");
            using TemplateTokenReader reader = new(source, document, new TestTemplateSourceResolver());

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

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                    Assert.That(tokens.Count(static token => token is EosToken), Is.EqualTo(1));
                    Assert.That(tokens.All(token => token.Document == document), Is.True);
                    Assert.That(reader.Current, Is.Null);
                    Assert.That(reader.IsComplete, Is.True);
                    Assert.That(reader.MoveNext(), Is.False);
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldInlineIncludedSourcesAtCurrentIndentation()
        {
            SourceDocument
                entryDocument = CreateDocument("entry.pug"),
                childDocument = CreateDocument("child.pug");

            TestTemplateSourceResolver resolver = new TestTemplateSourceResolver()
                .Add("entry", "html\n  include child\nfooter", entryDocument)
                .Add("child", "nav\n  a Link", childDocument);

            using TemplateTokenReader reader = new("entry", resolver);

            List<Token> tokens = ReadAll(reader);
            TagToken[] tags = tokens.OfType<TagToken>().ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(resolver.EntryRequests, Has.Count.EqualTo(1));
                    Assert.That(resolver.EntryRequests[0], Is.EqualTo("entry"));
                    Assert.That(resolver.IncludeRequests, Has.Count.EqualTo(1));
                    Assert.That(resolver.IncludeRequests[0].Reference, Is.EqualTo("child"));
                    Assert.That(resolver.IncludeRequests[0].ReferringDocument, Is.SameAs(entryDocument));
                    Assert.That(tags.Select(static tag => tag.Value), Is.EqualTo(s_composedTagValues));
                    Assert.That(tags.Select(static tag => tag.Document), Is.EqualTo(new[] { entryDocument, childDocument, childDocument, entryDocument }));
                    Assert.That(tokens.OfType<IndentToken>().Select(static indent => indent.Width), Is.EqualTo(s_indentationWidths));
                    Assert.That(tokens.Any(static token => token is IncludeToken), Is.False);
                    Assert.That(tokens.Count(static token => token is EosToken), Is.EqualTo(1));
                    Assert.That(resolver.GetReaders("entry").Single().IsDisposed, Is.True);
                    Assert.That(resolver.GetReaders("child").Single().IsDisposed, Is.True);
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldCollectDistinctNormalizedUsings()
        {
            SourceDocument
                entryDocument = CreateDocument("entry.pug"),
                childDocument = CreateDocument("child.pug");

            TestTemplateSourceResolver resolver = new TestTemplateSourceResolver()
                .Add("entry", "using System.Text\nusing System.Collections.Generic\nusing System.Text\ninclude child\np", entryDocument)
                .Add("child", "using System . Text\nusing System.IO\nspan", childDocument);

            using TemplateTokenReader reader = new("entry", resolver);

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
            TestTemplateSourceResolver resolver = new TestTemplateSourceResolver()
                .Add("entry", "include shared\ninclude shared", CreateDocument("entry.pug"))
                .Add("shared", "span", CreateDocument("shared.pug"));

            using TemplateTokenReader reader = new("entry", resolver);

            List<Token> tokens = ReadAll(reader);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo(s_repeatedTagValues));
                    Assert.That(resolver.GetReaders("shared").Count, Is.EqualTo(2));
                    Assert.That(resolver.GetReaders("shared").All(static source => source.IsDisposed), Is.True);
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldWrapSourceResolutionFailures()
        {
            SourceDocument entryDocument = CreateDocument("entry.pug");
            IOException innerException = new("Source not found.");
            TestTemplateSourceResolver resolver = new TestTemplateSourceResolver()
                .Add("entry", "include missing", entryDocument);
            resolver.Fail("missing", innerException);

            using TemplateTokenReader reader = new("entry", resolver);

            TemplateCompositionException exception = Assert.Throws<TemplateCompositionException>(() => reader.MoveNext())!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Message, Is.EqualTo("Failed to resolve included template \"missing\"."));
                    Assert.That(exception.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(exception.Document, Is.SameAs(entryDocument));
                    Assert.That(exception.InnerException, Is.SameAs(innerException));
                    Assert.That(resolver.IncludeRequests, Has.Count.EqualTo(1));
                    Assert.That(resolver.IncludeRequests[0].Reference, Is.EqualTo("missing"));
                    Assert.That(resolver.IncludeRequests[0].ReferringDocument, Is.SameAs(entryDocument));
                }
            );
        }

        [Test]
        public static void MoveNext_ShouldRejectCircularReferences()
        {
            SourceDocument
                entryDocument = CreateDocument("entry.pug"),
                childDocument = CreateDocument("child.pug");

            TestTemplateSourceResolver resolver = new TestTemplateSourceResolver()
                .Add("entry", "include child", entryDocument)
                .Add("child", "include entry", childDocument);

            TemplateTokenReader reader = new("entry", resolver);

            TemplateCompositionException exception = Assert.Throws<TemplateCompositionException>(() => reader.MoveNext())!;
            IReadOnlyList<TrackingTextReader>
                entryReaders = resolver.GetReaders("entry"),
                childReaders = resolver.GetReaders("child");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Message, Is.EqualTo("Circular template reference: entry.pug -> child.pug -> entry.pug"));
                    Assert.That(exception.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(exception.Document, Is.SameAs(childDocument));
                    Assert.That(entryReaders.Count, Is.EqualTo(2));
                    Assert.That(entryReaders[0].IsDisposed, Is.False);
                    Assert.That(entryReaders[1].IsDisposed, Is.True);
                    Assert.That(childReaders.Single().IsDisposed, Is.False);
                }
            );

            reader.Dispose();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(entryReaders.All(static source => source.IsDisposed), Is.True);
                    Assert.That(childReaders.Single().IsDisposed, Is.True);
                }
            );
        }

        [Test]
        public static void Dispose_ShouldDisposeAllOwnedSourcesAndRejectFurtherReads()
        {
            TestTemplateSourceResolver resolver = new TestTemplateSourceResolver()
                .Add("entry", "include child", CreateDocument("entry.pug"))
                .Add("child", "span", CreateDocument("child.pug"));

            TemplateTokenReader reader = new("entry", resolver);
            Assert.That(reader.MoveNext(), Is.True);

            TrackingTextReader
                entryReader = resolver.GetReaders("entry").Single(),
                childReader = resolver.GetReaders("child").Single();

            reader.Dispose();
            reader.Dispose();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(entryReader.IsDisposed, Is.True);
                    Assert.That(childReader.IsDisposed, Is.True);
                    Assert.That(reader.Current, Is.Null);
                    Assert.Throws<ObjectDisposedException>(() => reader.MoveNext());
                }
            );
        }

        [Test]
        public static void Dispose_ShouldLeaveCallerOwnedTextReaderOpen()
        {
            TrackingTextReader source = new("p");
            TemplateTokenReader reader = new(source, document: null, new TestTemplateSourceResolver());

            Assert.That(reader.MoveNext(), Is.True);
            reader.Dispose();

            Assert.That(source.IsDisposed, Is.False);

            source.Dispose();
            Assert.That(source.IsDisposed, Is.True);
        }

        [Test]
        public static void Reset_ShouldThrowNotImplementedException()
        {
            using StringReader source = new("p");
            using TemplateTokenReader reader = new(source);

            Assert.Throws<NotImplementedException>(() => ((IEnumerator) reader).Reset());
        }
    }
}
