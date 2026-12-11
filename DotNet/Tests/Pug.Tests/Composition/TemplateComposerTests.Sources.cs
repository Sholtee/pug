/********************************************************************************
* TemplateComposerTests.Sources.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;
using Moq;
using Moq.Protected;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using CodeAnalysis;
    using Compilation;
    using Lexer;

    internal sealed partial class TemplateComposerTests
    {
        #region Private
        private static Mock<TextReader> CreateReaderMock(TextReader source, MockRepository? mocks = null)
        {
            Mock<TextReader> reader = mocks?.Create<TextReader>() ?? new(MockBehavior.Strict);
            reader
                .Setup(mock => mock.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns((char[] buffer, int index, int count) => source.Read(buffer, index, count));
            reader.Protected().Setup("Dispose", true, true);

            return reader;
        }

        #endregion

        [Test]
        public static void Compose_ShouldStopForCanceledToken()
        {
            CancellationToken cancellationToken = new(canceled: true);
            using StringReader source = new("p Text");

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => _ = TemplateComposer.Compose
                (
                    new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                    new CompositionRequest
                    (
                        new TemplateReference(null),
                        new DiagnosticBag()
                    )
                    {
                        SourceReader = source,
                        CancellationToken = cancellationToken
                    }
                )
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [TestCase("include")]
        [TestCase("extends")]
        [TestCase("include:plain")]
        public static void Compose_ShouldResolveExtensionlessReference(string directive)
        {
            SourceDocument
                entry = Document("Entry.pug"),
                child = Document("Child.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(child))
                .Returns(() => new StringReader("p Child"));

            ComposedTemplate template = ComposeText($"{directive} Child", entry, sourceFactory.Object);

            Assert.That(template.IsValid, Is.True);
            Assert.That(template.Dependencies.Select(static dependency => dependency.Document), Does.Contain(child));
            sourceFactory.Verify(factory => factory(child), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldFailForExtensionlessIncludeWhenPugFileIsMissing()
        {
            string childPath = Path.GetFullPath("Child.pug");

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(new SourceDocument("Child.pug", childPath))).Throws<FileNotFoundException>();

            ComposedTemplate template = ComposeText
            (
                "include Child",
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                sourceFactory.Object
            );

            Assert.That(template.IsValid, Is.False);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Diagnostics.Single().Message, Is.EqualTo("Failed to resolve included template \"Child\"."));
                    Assert.That(template.Diagnostics.Single().Code, Is.EqualTo("PUG018"));
                    Assert.That(template.Diagnostics.Single().Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(template.Dependencies.Select(static dependency => dependency.Document?.FilePath), Does.Contain(childPath));
                }
            );

            sourceFactory.Verify(factory => factory(new SourceDocument("Child.pug", childPath)), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase("include Entry")]
        [TestCase("extends Entry")]
        public static void Compose_ShouldReportExtensionlessSelfReferenceCycle(string source)
        {
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            ComposedTemplate template = ComposeText
            (
                source,
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                sourceFactory.Object
            );

            Assert.That(template.IsValid, Is.False);
            Assert.That(template.Diagnostics.Single().Message, Is.EqualTo("Circular template reference: Entry.pug -> Entry.pug"));
            Assert.That(template.Diagnostics.Single().Code, Is.EqualTo("PUG019"));
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldScopeSourceFailureToCurrentCall()
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(document))
                .Throws<FileNotFoundException>();
            Diagnostic previous = new("TEST001", "Previous error", DiagnosticSeverity.Error);
            DiagnosticBag diagnostics = [previous];

            ComposedTemplate result = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(document),
                    diagnostics
                )
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Failed to resolve template \"Entry.pug\"."));
                    Assert.That(result.Diagnostics[0].Code, Is.EqualTo("PUG016"));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics[0].Document, Is.SameAs(document));
                    Assert.That(diagnostics, Is.EqualTo(new[] { previous }.Concat(result.Diagnostics)));
                }
            );

            sourceFactory.Verify(factory => factory(document), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase("include Missing.pug", "Failed to resolve included template \"Missing.pug\".", 1, false)]
        [TestCase("include Missing.pug", "Failed to resolve included template \"Missing.pug\".", 1, true)]
        [TestCase("extends Missing.pug", "Failed to resolve extended template \"Missing.pug\".", 1, false)]
        [TestCase("extends Missing.pug", "Failed to resolve extended template \"Missing.pug\".", 1, true)]
        [TestCase("include:markdown Missing.md", "Failed to resolve included template \"Missing.md\".", 18, false)]
        [TestCase("include:markdown Missing.md", "Failed to resolve included template \"Missing.md\".", 18, true)]
        public static void Compose_ShouldReportRelativeReferenceWithoutSourcePathAtDirective(string input, string message, int column, bool anonymous)
        {
            SourceDocument? document = anonymous ? null : new SourceDocument("Entry.pug");

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = ComposeText
            (
                input,
                document,
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo(message));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(result.Diagnostics[0].Document, Is.SameAs(document));
                }
            );

            sourceFactory.Verify(factory => factory(It.IsAny<SourceDocument>()), Times.Never);
        }

        [Test]
        public static void Compose_ShouldPropagateReferencedSourceCancellation()
        {
            string entryFilePath = FixtureFile("Includes", "MissingSource", "Entry.pug");
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath(entryFilePath)),
                includedDocument = new("Missing.pug", Path.GetFullPath(Path.Combine(Path.GetDirectoryName(entryFilePath)!, "Missing.pug")));

            CancellationToken cancellationToken = new(canceled: true);
            OperationCanceledException cancellationException = new(cancellationToken);

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(entryDocument)).Returns(() => File.OpenText(entryFilePath));
            sourceFactory.Setup(factory => factory(includedDocument)).Throws(cancellationException);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => _ = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source(entryFilePath),
                    new DiagnosticBag()
                )
            ))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception, Is.SameAs(cancellationException));
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
                }
            );
            sourceFactory.Verify(factory => factory(entryDocument), Times.Once);
            sourceFactory.Verify(factory => factory(includedDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // The body exceeds the reader's look-ahead buffer, exposing any return before tokenization has forced end-of-source.
        [TestCase("\n//- Leading comment\nusing System.Text\n//- Header comment\n", false)]
        [TestCase("\n//- Leading comment\nusing System.Text\n//- Header comment\n", true)]
        public static void Compose_ShouldReadEntireLargeSourceBeforeReturn(string preamble, bool included)
        {
            string text = preamble + string.Concat(Enumerable.Repeat("p content\n", 2_000));

            using StringReader source = new(text);
            using StringReader entry = new("include Child.pug");
            Mock<TextReader> sourceReader = CreateReaderMock(source);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            SourceDocument childDocument = new("Child.pug", Path.GetFullPath("Child.pug"));

            if (included)
                sourceFactory.Setup(factory => factory(childDocument)).Returns(sourceReader.Object);

            SourceDocument? document = included ? new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")) : null;
            ComposedTemplate template = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(document),
                    new DiagnosticBag()
                )
                {
                    SourceReader = included ? entry : sourceReader.Object
                }
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Peek(), Is.EqualTo(-1));
                    Assert.That(template.Tokens!.OfType<TagToken>().Count(), Is.EqualTo(2_000));
                }
            );
            if (included)
                sourceFactory.Verify(factory => factory(childDocument), Times.Once);
        }

        // Every inheritance layer exceeds the read-ahead buffer, so each reader must reach end-of-source before composition returns.
        [Test]
        public static void Compose_ShouldReadEntireLargeInheritanceChainBeforeReturn()
        {
            string
                trailingContent = string.Concat(Enumerable.Repeat("p trailing\n", 2_000)),
                entryText = "extends Parent.pug\nblock content\n  p replacement\n" + trailingContent,
                parentText = "extends Root.pug\n" + trailingContent,
                rootText = "html\n  block content\n    p original\n" + trailingContent;

            using StringReader
                entrySource = new(entryText),
                parentSource = new(parentText),
                rootSource = new(rootText);
            Mock<TextReader>
                entry = CreateReaderMock(entrySource),
                parent = CreateReaderMock(parentSource),
                root = CreateReaderMock(rootSource);
            SourceDocument
                parentDocument = new("Parent.pug", Path.GetFullPath("Parent.pug")),
                rootDocument = new("Root.pug", Path.GetFullPath("Root.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(parentDocument)).Returns(parent.Object);
            sourceFactory.Setup(factory => factory(rootDocument)).Returns(root.Object);

            ComposedTemplate template = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference
                    (
                        new SourceDocument
                        (
                            "Entry.pug",
                            Path.GetFullPath("Entry.pug")
                        )
                    ),
                    new DiagnosticBag()
                )
                {
                    SourceReader = entry.Object
                }
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.IsValid, Is.True);
                    Assert.That(entrySource.Peek(), Is.EqualTo(-1));
                    Assert.That(parentSource.Peek(), Is.EqualTo(-1));
                    Assert.That(rootSource.Peek(), Is.EqualTo(-1));
                }
            );
            sourceFactory.Verify(factory => factory(parentDocument), Times.Once);
            sourceFactory.Verify(factory => factory(rootDocument), Times.Once);
        }

        [TestCase("")]
        [TestCase("\n//- Comment\n")]
        [TestCase("using System.Text")]
        [TestCase("using System.Text\n//- Comment\n")]
        public static void Compose_ShouldCompleteForPreambleWithoutBody(string text)
        {
            using StringReader source = new(text);

            IReadOnlyList<Token> tokens = TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(null),
                    new DiagnosticBag()
                )
                {
                    SourceReader = source
                }
            ).Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens[tokens.Count - 1], Is.TypeOf<EosToken>());
                    Assert.That(tokens.Count(static token => token is EosToken), Is.EqualTo(1));
                }
            );
        }

        [TestCase("Includes", "OwnedSources", null, new[] { "Entry.pug", "Child.pug" })]
        [TestCase("Includes", "MissingSource", "PUG018", new[] { "Entry.pug", "Missing.pug" })]
        [TestCase("Includes", "CircularReferences", "PUG019", new[] { "Entry.pug", "Child.pug" })]
        [TestCase("Extends", "UnknownBlock", "PUG020", new[] { "Entry.pug", "Root.pug" })]
        [TestCase("Extends", "MissingParent", "PUG017", new[] { "Entry.pug", "Missing.pug" })]
        [TestCase("Mixed", "IncludeExtendsCycle", "PUG019", new[] { "Entry.pug", "Child.pug" })]
        [TestCase("Mixed", "ExtendsIncludeCycle", "PUG019", new[] { "Entry.pug", "Root.pug" })]
        public static void Compose_ShouldDisposeOwnedSources(string category, string fixture, string? expectedError, string[] expectedSources)
        {
            MockRepository mocks = new(MockBehavior.Strict);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = mocks.Create<Func<SourceDocument, TextReader>>();
            sourceFactory
                .Setup(factory => factory(It.IsAny<SourceDocument>()))
                .Returns<SourceDocument>
                (
                    document =>
                    {
                        StringReader source = new(File.ReadAllText(document.FilePath!));
                        Mock<TextReader> reader = CreateReaderMock(source, mocks);
                        reader.Protected().Setup("Dispose", true, true).Callback(source.Dispose).Verifiable(Times.Once);
                        return reader.Object;
                    }
                );

            ComposedTemplate result = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source
                    (
                        FixtureFile(category, fixture, "Entry.pug")
                    ),
                    new DiagnosticBag()
                )
            );

            Assert.That(result.IsValid, Is.EqualTo(expectedError is null));
            Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Code), Is.EqualTo(expectedError is null ? Array.Empty<string>() : new[] { expectedError }));
            Assert.That(sourceFactory.Invocations.Select(static invocation => ((SourceDocument) invocation.Arguments[0]!).Name), Is.EquivalentTo(expectedSources));
            mocks.Verify();
        }

        [TestCase("Includes", "EntryEnd", true)]
        [TestCase("Extends", "RootBlocks", false)]
        public static void Compose_ShouldLeaveCallerOwnedReaderOpen(string category, string fixture, bool expectedValid)
        {
            using StringReader source = new
            (
                File.ReadAllText
                (
                    FixtureFile(category, fixture, "Entry.pug")
                )
            );
            Mock<TextReader> reader = CreateReaderMock(source);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(null),
                    new DiagnosticBag()
                )
                {
                    SourceReader = reader.Object
                }
            );

            Assert.That(result.IsValid, Is.EqualTo(expectedValid));
            reader.Protected().Verify("Dispose", Times.Never(), true, true);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldResolveReferencesRelativeToSuppliedReaderPath()
        {
            using StringReader source = new("p Supplied\ninclude Child.pug");
            Mock<TextReader> reader = CreateReaderMock(source);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup
                (
                    factory => factory(Document("Child.pug"))
                )
                .Returns
                (
                    () => new StringReader("span Included")
                );

            ComposedTemplate result = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference
                    (
                        Document("Entry.pug")
                    ),
                    new DiagnosticBag()
                )
                {
                    SourceReader = reader.Object
                }
            );

            Assert.That(result.IsValid, Is.True);
            Assert.That(WriteTokens(result), Is.EqualTo("p Supplied\nspan Included"));
            reader
                .Protected()
                .Verify("Dispose", Times.Never(), true, true);
            sourceFactory.Verify(factory => factory(Document("Child.pug")), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldRetainPhysicalEntryDocumentOnAllTokens()
        {
            string entryFilePath = FixtureFile("Includes", "EntryEnd", "Entry.pug");
            IReadOnlyList<Token> tokens = TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source(entryFilePath),
                    new DiagnosticBag()
                )
            ).Tokens!;
            SourceDocument? document = tokens[0].SourceSpan.Document;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.All(token => token.SourceSpan.Document == document), Is.True);
                    Assert.That(document!.FilePath, Is.EqualTo(Path.GetFullPath(entryFilePath)));
                }
            );
        }

        [TestCase("include Missing.pug", "Missing.pug", "Failed to resolve included template \"Missing.pug\".", "PUG018", 1, true)]
        [TestCase("extends Missing.pug\nblock content\n  p First\nblock content\n  p Second", "Missing.pug", "Failed to resolve extended template \"Missing.pug\".", "PUG017", 1, false)]
        [TestCase("include article.md", "article.md", "Failed to resolve included template \"article.md\".", "PUG018", 1, true)]
        [TestCase("include:markdown(breaks=true) article.md", "article.md", "Failed to resolve included template \"article.md\".", "PUG018", 31, true)]
        public static void Compose_ShouldReportReferencedSourceFailureAtDirective
        (
            string input,
            string fileName,
            string expectedMessage,
            string expectedCode,
            int column,
            bool tokensAvailable
        )
        {
            SourceDocument
                entry = Document("Entry.pug"),
                referenced = Document(fileName);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(referenced))
                .Throws<IOException>();

            ComposedTemplate result = ComposeText(input, entry, sourceFactory.Object);
            Diagnostic diagnostic = result.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens is not null, Is.EqualTo(tokensAvailable));
                    Assert.That(diagnostic.Message, Is.EqualTo(expectedMessage));
                    Assert.That(diagnostic.Code, Is.EqualTo(expectedCode));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(diagnostic.Document, Is.SameAs(entry));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(result.Dependencies, Is.EquivalentTo(new[] { new TemplateReference(entry), new TemplateReference(referenced, fileName == "article.md") }));
                }
            );
            sourceFactory.Verify(factory => factory(referenced), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }
    }
}
