/********************************************************************************
* TemplateComposerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using Moq;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Compilation;
    using Exceptions;
    using Lexer;
    using TestUtilities;

    [TestFixture]
    internal sealed class TemplateComposerTests
    {
        #region Private
        private sealed class CountingTextReader(string source) : StringReader(source)
        {
            public int CharactersRead { get; private set; }

            public override int Read(char[] buffer, int index, int count)
            {
                int read = base.Read(buffer, index, count);
                CharactersRead += read;
                return read;
            }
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

        private static string PugFilesDirectory => Path.Combine(Environment.CurrentDirectory, "Composition", "PugFiles");

        private static string TemplateComposerPugFilesDirectory => Path.Combine(PugFilesDirectory, "TemplateComposer");

        private static string FixtureDirectory(string category, string fixture) => Path.Combine(TemplateComposerPugFilesDirectory, category, fixture);

        private static string FixtureFile(string category, string fixture, string fileName) => Path.Combine(FixtureDirectory(category, fixture), fileName);

        private static Dictionary<string, string> CreateContextDependentCycleSources(string directory) => new()
        {
            [Path.Combine(directory, "A.pug")] = "block content\n  p default\n",
            [Path.Combine(directory, "B.pug")] = "extends A.pug\nblock content\n  include D.pug\n",
            [Path.Combine(directory, "D.pug")] = "extends B.pug\nblock content\n  p safe\n"
        };

        private static string Process(string category, string fixture, out string[] usings)
        {
            ComposedTemplate template = TemplateComposer.Compose(FixtureFile(category, fixture, "Entry.pug"), CompilationOptions.Default.SourceFactory);
            Assert.That(template.IsValid, Is.True, string.Join("\n", template.Diagnostics.Select(static diagnostic => diagnostic.Message)));
            using StringWriter output = new() { NewLine = "\n" };

            new TokenWriter(output).Write(template.Tokens!);
            usings = [.. template.Usings.Select(static @using => @using.ToFullString())];

            return output.ToString();
        }

        private static string Process(string category, string fixture) => Process(category, fixture, out _);

        private static string ReadExpected(string category, string fixture, string fileName) =>
            File.ReadAllText(FixtureFile(category, fixture, fileName)).NormalizeLineEndings();
        #endregion

        [Test]
        public static void Compose_ShouldEndWithEndOfSourceToken()
        {
            string entryFilePath = FixtureFile("Includes", "EntryEnd", "Entry.pug");
            ComposedTemplate template = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory);
            SourceDocument? document = template.Tokens![0].SourceSpan.Document;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Tokens![template.Tokens!.Count - 1], Is.TypeOf<EosToken>());
                    Assert.That(template.Tokens!.Count(static token => token is EosToken), Is.EqualTo(1));
                    Assert.That(template.Tokens!.All(token => token.SourceSpan.Document == document), Is.True);
                    Assert.That(document!.FilePath, Is.EqualTo(Path.GetFullPath(entryFilePath)));
                }
            );
        }

        [Test]
        public static void Compose_CanceledTokenShouldStopComposition()
        {
            CancellationToken cancellationToken = new(canceled: true);
            using StringReader source = new("p Text");

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => _ = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory, cancellationToken: cancellationToken)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static void Compose_ShouldInlineIncludedSourcesAtCurrentIndentation()
        {
            string
                entryFilePath = Path.Combine(TemplateComposerPugFilesDirectory, "Includes", "Pages", "Entry.pug"),
                childFilePath = Path.Combine(TemplateComposerPugFilesDirectory, "Includes", "Shared", "Child.pug"),
                expectedFilePath = Path.Combine(TemplateComposerPugFilesDirectory, "Includes", "Pages", "Expanded.pug");

            SourceDocument
                entryDocument = new(Path.GetFileName(entryFilePath), Path.GetFullPath(entryFilePath)),
                childDocument = new(Path.GetFileName(childFilePath), Path.GetFullPath(childFilePath));

            IReadOnlyList<Token> tokens = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory).Tokens!;
            TagToken[] tags = [.. tokens.OfType<TagToken>()];

            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(output.ToString(), Is.EqualTo(File.ReadAllText(expectedFilePath).NormalizeLineEndings()));
                    Assert.That(tags.Select(static tag => tag.Value), Is.EqualTo((string[]) ["html", "nav", "a", "footer"]));
                    Assert.That(tags.Select(static tag => tag.SourceSpan.Document), Is.EqualTo(new[] { entryDocument, childDocument, childDocument, entryDocument }));
                    Assert.That(tokens.OfType<IndentToken>().Select(static indent => indent.Width), Is.EqualTo((int[]) [2, 4]));
                    Assert.That(tokens.OfType<OutdentToken>().Select(static outdent => outdent.Width), Is.EqualTo((int[]) [2, 0]));
                    Assert.That(tokens.Any(static token => token is IncludeToken), Is.False);
                    Assert.That(tokens.Count(static token => token is EosToken), Is.EqualTo(1));
                }
            );
        }

        [TestCase("include", "Child", "Child.pug", false)]
        [TestCase("include", "../Shared.v1/Child", "../Shared.v1/Child.pug", false)]
        [TestCase("include", "Child", "Child.pug", true)]
        [TestCase("include", "Child.pug", "Child.pug", false)]
        [TestCase("include", "Child.template", "Child.template", false)]
        [TestCase("include", ".Child", ".Child", false)]
        [TestCase("include", "Child.", "Child..pug", false)]
        [TestCase("extends", "Child", "Child.pug", false)]
        [TestCase("extends", "Child", "Child.pug", true)]
        [TestCase("include:plain", "Child", "Child.pug", false)]
        [TestCase("include:plain", "Child.txt", "Child.txt", false)]
        public static void Compose_ShouldResolveReferenceExtensions(string directive, string referencePath, string expectedPath, bool absolute)
        {
            string
                entryPath = Path.GetFullPath(Path.Combine("Views", "Entry.pug")),
                referencedPath = Path.GetFullPath(Path.Combine("Views", expectedPath));
            SourceDocument referencedDocument = new(Path.GetFileName(expectedPath), referencedPath);

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(referencedDocument)).Returns(() => new StringReader("p child"));

            if (absolute)
                referencePath = Path.GetFullPath(Path.Combine("Views", referencePath));

            using StringReader entry = new($"{directive} {referencePath}");
            ComposedTemplate template = TemplateComposer.Compose(new SourceDocument("Entry.pug", entryPath), entry, sourceFactory.Object);

            Assert.That(template.IsValid, Is.True);
            Assert.That(template.Dependencies.Select(static dependency => dependency.Document), Does.Contain(referencedDocument));

            sourceFactory.Verify(factory => factory(referencedDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_IncludeWithoutExtensionShouldFailWhenPugFileIsMissing()
        {
            string childPath = Path.GetFullPath("Child.pug");
            using StringReader entry = new("include Child");

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(new SourceDocument("Child.pug", childPath))).Throws<FileNotFoundException>();

            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                entry,
                sourceFactory.Object
            );

            Assert.That(template.IsValid, Is.False);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Diagnostics.Single().Message, Is.EqualTo("Failed to resolve included template \"Child\"."));
                    Assert.That(template.Diagnostics.Single().Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(template.Dependencies.Select(static dependency => dependency.Document?.FilePath), Does.Contain(childPath));
                }
            );

            sourceFactory.Verify(factory => factory(new SourceDocument("Child.pug", childPath)), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase("include Entry")]
        [TestCase("extends Entry")]
        public static void Compose_ExtensionlessSelfReferenceShouldReportCycle(string source)
        {
            using StringReader entry = new(source);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                entry,
                sourceFactory.Object
            );

            Assert.That(template.IsValid, Is.False);
            Assert.That(template.Diagnostics.Single().Message, Is.EqualTo("Circular template reference: Entry.pug -> Entry.pug"));
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldReplaceFilteredIncludePathWithLiteralPipelessText()
        {
            string
                entryFilePath = FixtureFile("Includes", "FilteredInclude", "Entry.pug"),
                includedFilePath = Path.GetFullPath(FixtureFile("Includes", "FilteredInclude", "article.md"));
            SourceDocument
                entryDocument = new(Path.GetFileName(entryFilePath), Path.GetFullPath(entryFilePath)),
                includedDocument = new(Path.GetFileName(includedFilePath), includedFilePath);

            IReadOnlyList<Token> tokens = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory).Tokens!;
            StartPipelessTextToken pipelessText = tokens.OfType<StartPipelessTextToken>().Single();
            TextInterpolationToken interpolation = tokens.OfType<TextInterpolationToken>().Single();
            LiteralExpressionSyntax literal = (LiteralExpressionSyntax) interpolation.Expression.Syntax;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.OfType<FilteredIncludeToken>().Single().Value, Is.EqualTo("markdown"));
                    Assert.That(tokens.Any(static token => token is IncludePathToken), Is.False);
                    Assert.That(pipelessText.SourceSpan.Document, Is.EqualTo(entryDocument));
                    Assert.That(pipelessText.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 18)));
                    Assert.That(pipelessText.SourceSpan.End, Is.EqualTo(new SourceLocation(1, 28)));
                    Assert.That(interpolation.SourceSpan.Document, Is.EqualTo(includedDocument));
                    Assert.That(interpolation.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(interpolation.SourceSpan.End, Is.EqualTo(new SourceLocation(4, 1)));
                    Assert.That(literal.Token.ValueText, Is.EqualTo(File.ReadAllText(includedFilePath)));
                    Assert.That(interpolation.MustEscape, Is.True);
                }
            );
        }

        [Test]
        public static void Compose_RawIncludeShouldRetainLiteralSourceLocation()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                includedDocument = new("Partial.txt", Path.GetFullPath("Partial.txt"));
            using StringReader entry = new("include Partial.txt");
            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, _ => new StringReader("<b>#{Missing}</b>\n"));
            TextInterpolationToken content = result.Tokens!.OfType<TextInterpolationToken>().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(content.SourceSpan.Document, Is.EqualTo(includedDocument));
                    Assert.That(content.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(content.SourceSpan.End, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(result.Dependencies, Does.Contain(new TemplateReference(includedDocument, isLiteral: true)));
                }
            );
        }

        [TestCase("include:markdown(breaks=true)", 31)]
        [TestCase("include", 1)]
        public static void Compose_LiteralIncludeFailureShouldReportSourceAndDependency(string directive, int column)
        {
            string entryFilePath = Path.GetFullPath(Path.Combine("Templates", "Entry.pug"));
            SourceDocument
                entryDocument = new("Entry.pug", entryFilePath),
                includedDocument = new("article.md", Path.GetFullPath(Path.Combine("Templates", "article.md")));
            IOException innerException = new("Source not found.");

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(includedDocument)).Throws(innerException);

            using StringReader entry = new($"{directive} article.md");

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Failed to resolve included template \"article.md\"."));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(entryDocument));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                    Assert.That(result.Dependencies, Does.Contain(new TemplateReference(includedDocument, isLiteral: true)));
                }
            );
            sourceFactory.Verify(factory => factory(includedDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldCollectDistinctNormalizedUsings()
        {
            ComposedTemplate template = TemplateComposer.Compose(FixtureFile("Includes", "DistinctUsings", "Entry.pug"), CompilationOptions.Default.SourceFactory);

            IReadOnlyList<Token> tokens = template.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings.Select(static @using => @using.ToFullString()), Is.EquivalentTo((string[]) ["System.Text", "System.Collections.Generic", "System.IO"]));
                    Assert.That(tokens.Any(static token => token is UsingToken), Is.False);
                    Assert.That(tokens.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo((string[]) ["span", "p"]));
                }
            );
        }

        [TestCase("include Leaf.pug")]
        [TestCase("extends Layout.pug\nblock content\n  include Leaf.pug")]
        public static void Compose_ShouldPreserveIndentationForLeadingNestedIncludesAndFollowingSiblings(string middle)
        {
            Dictionary<string, string> sources = new(StringComparer.Ordinal)
            {
                ["Middle.pug"] = middle,
                ["Layout.pug"] = "block content\n  p Original",
                ["Leaf.pug"] = "section\n  p Nested"
            };

            using StringReader source = new("main\n  include Middle.pug\n  p After");

            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                source,
                document => new StringReader(sources[document.Name])
            );

            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(template.Tokens!);

            Assert.That(output.ToString().TrimEnd('\n'), Is.EqualTo("main\n  section\n    p Nested\n  p After"));
        }

        [Test]
        public static void Compose_ShouldKeepSiblingIncludeIndentationIndependent()
        {
            Dictionary<string, string> sources = new(StringComparer.Ordinal)
            {
                ["Child.pug"] = "extends Layout.pug\nblock content\n  include Leaf.pug",
                ["Layout.pug"] = "article\n  block content\n    p Default",
                ["Leaf.pug"] = "div\n  p Nested"
            };

            using StringReader source = new("main\n  include Child.pug\n  section\n    include Child.pug\n  include Child.pug\ninclude Child.pug\np After");

            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                source,
                document => new StringReader(sources[document.Name])
            );

            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(template.Tokens!);

            Assert.That
            (
                output.ToString().TrimEnd('\n'),
                Is.EqualTo("main\n  article\n    div\n      p Nested\n  section\n    article\n      div\n        p Nested\n  article\n    div\n      p Nested\narticle\n  div\n    p Nested\np After")
            );
        }

        [TestCase("p After", "p Before\np First\n\np Last\np After")]
        [TestCase("section\n  p After", "p Before\np First\n\np Last\nsection\n  p After")]
        [TestCase("", "p Before\np First\n\np Last")]
        public static void Compose_ShouldSeparateNestedBlockBodiesFromFollowingContent(string following, string expected)
        {
            string root = "p Before\nblock outer\n  block inner\n  block empty\n" + following;

            using StringReader source = new("extends Root.pug\nblock prepend inner\n  p First\nblock append outer\n  p Last");

            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                source,
                _ => new StringReader(root)
            );

            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(template.Tokens!);

            Assert.That(output.ToString().TrimEnd('\n'), Is.EqualTo(expected));
        }

        [Test]
        public static void Compose_ShouldRetainOuterBlockBoundarySourceAfterNestedEmission()
        {
            using StringReader source = new("extends Root.pug\nblock inner\n  p Replacement");

            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                source,
                _ => new StringReader("block outer\n  block inner\n    p Default\np After")
            );

            NewlineToken boundary = template.Tokens!.OfType<NewlineToken>().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(boundary.SourceSpan.Document, Is.EqualTo(new SourceDocument("Root.pug", Path.GetFullPath("Root.pug"))));
                    Assert.That(boundary.SourceSpan.Start, Is.EqualTo(new SourceLocation(4, 2)));
                }
            );
        }

        [Test]
        public static void Compose_ShouldAllowSequentialIncludesOfTheSameSource()
        {
            string
                entryFilePath = FixtureFile("Includes", "SequentialIncludes", "Entry.pug"),
                sharedFilePath = Path.GetFullPath(FixtureFile("Includes", "SequentialIncludes", "Shared.pug"));
            List<TrackingTextReader> sharedReaders = [];

            IReadOnlyList<Token> tokens = TemplateComposer.Compose
            (
                entryFilePath,
                document =>
                {
                    TrackingTextReader reader = new(document.FilePath!);
                    if (document.FilePath == sharedFilePath)
                        sharedReaders.Add(reader);
                    return reader;
                }
            ).Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo((string[]) ["span", "span"]));
                    Assert.That(sharedReaders, Has.Count.EqualTo(1));
                    Assert.That(sharedReaders.All(static source => source.IsDisposed), Is.True);
                }
            );
        }

        [Test]
        public static void Compose_ShouldReportEntrySourceResolutionFailures()
        {
            string entryFilePath = FixtureFile("Includes", "MissingSource", "Entry.pug");
            SourceDocument entryDocument = new("Entry.pug", Path.GetFullPath(entryFilePath));
            IOException innerException = new("Source not found.");

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(entryDocument)).Throws(innerException);

            ComposedTemplate result = TemplateComposer.Compose(entryFilePath, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Failed to resolve template \"Entry.pug\"."));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(entryDocument));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                }
            );

            sourceFactory.Verify(factory => factory(entryDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_EmptyEntryPathShouldReportPathResolutionFailure()
        {
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = TemplateComposer.Compose("", sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Failed to resolve template \"\"."));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics[0].Document, Is.Null);
                }
            );

            sourceFactory.Verify(factory => factory(It.IsAny<SourceDocument>()), Times.Never);
        }

        [TestCase("include Missing.pug", "Failed to resolve included template \"Missing.pug\".", 1)]
        [TestCase("extends Missing.pug", "Failed to resolve extended template \"Missing.pug\".", 1)]
        [TestCase("include:markdown Missing.md", "Failed to resolve included template \"Missing.md\".", 18)]
        public static void Compose_RelativeReferenceWithoutSourcePathShouldReportDirective(string input, string message, int column)
        {
            SourceDocument document = new("Entry.pug");
            using StringReader entry = new(input);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = TemplateComposer.Compose(document, entry, sourceFactory.Object);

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
        public static void Compose_ShouldReportReferencedSourceResolutionFailures()
        {
            string entryFilePath = FixtureFile("Includes", "MissingSource", "Entry.pug");
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath(entryFilePath)),
                includedDocument = new("Missing.pug", Path.GetFullPath(Path.Combine(Path.GetDirectoryName(entryFilePath)!, "Missing.pug")));
            IOException innerException = new("Source not found.");

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(entryDocument)).Returns(() => File.OpenText(entryFilePath));
            sourceFactory.Setup(factory => factory(includedDocument)).Throws(innerException);

            ComposedTemplate result = TemplateComposer.Compose(entryFilePath, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Failed to resolve included template \"Missing.pug\"."));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(entryDocument));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                }
            );

            sourceFactory.Verify(factory => factory(entryDocument), Times.Once);
            sourceFactory.Verify(factory => factory(includedDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldNotWrapCancellationDuringReferencedSourceResolution()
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

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => _ = TemplateComposer.Compose(entryFilePath, sourceFactory.Object))!;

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

        [Test]
        public static void Compose_ShouldRejectCircularReferences()
        {
            string
                entryFilePath = Path.GetFullPath(FixtureFile("Includes", "CircularReferences", "Entry.pug")),
                childFilePath = Path.GetFullPath(FixtureFile("Includes", "CircularReferences", "Child.pug"));
            SourceDocument
                entryDocument = new("Entry.pug", entryFilePath),
                childDocument = new("Child.pug", childFilePath);

            using TrackingTextReader entryReader = new(entryFilePath), childReader = new(childFilePath);

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(entryDocument)).Returns(entryReader);
            sourceFactory.Setup(factory => factory(childDocument)).Returns(childReader);

            ComposedTemplate result = TemplateComposer.Compose(entryFilePath, sourceFactory.Object);
            Assert.That(result.IsValid, Is.False);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Circular template reference: Entry.pug -> Child.pug -> Entry.pug"));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(childDocument));
                    Assert.That(entryReader.IsDisposed, Is.True);
                    Assert.That(childReader.IsDisposed, Is.True);
                }
            );

            sourceFactory.Verify(factory => factory(entryDocument), Times.Once);
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldReportCycleWithRepeatedBlockOperations()
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using StringReader reader = new("extends Entry.pug\nblock content\n  p First\nblock content\n  p Second");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = TemplateComposer.Compose(document, reader, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Circular template reference: Entry.pug -> Entry.pug"));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldReportParentFailureWithRepeatedBlockOperations(bool lexingFailure)
        {
            SourceDocument entry = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using StringReader reader = new("extends Parent.pug\nblock content\n  p First\nblock content\n  p Second");

            ComposedTemplate result = TemplateComposer.Compose
            (
                entry,
                reader,
                _ => lexingFailure ? new StringReader("p(\n") : throw new IOException()
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens!, Is.Null);
                    Assert.That(result.Diagnostics.Count, Is.GreaterThanOrEqualTo(1));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(lexingFailure ? SourceDiagnosticOrigin.Lexer : SourceDiagnosticOrigin.Composition));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document!.Name), Is.EquivalentTo(new[] { "Entry.pug", "Parent.pug" }));
                }
            );
        }

        [Test]
        public static void Compose_ShouldReportSourceProviderExceptionsAtTheReferringDirective()
        {
            SourceDocument entry = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using StringReader reader = new("extends Parent.pug\nblock content\n  p First\nblock content\n  p Second");
            SourceException providerError = new("Provider failed", new SourceLocation(2, 3), new SourceDocument("Parent.pug"));

            ComposedTemplate result = TemplateComposer.Compose(entry, reader, _ => throw providerError);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Failed to resolve extended template \"Parent.pug\"."));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                    Assert.That(result.Diagnostics[0].Document, Is.SameAs(entry));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("include D.pug\ninclude B.pug\n")]
        [TestCase("include B.pug\ninclude D.pug\n")]
        public static void Compose_ShouldRejectContextDependentCircularReferenceRegardlessOfIncludeOrder(string entrySource)
        {
            string
                directory = Path.GetFullPath("ContextDependentCycle"),
                entryFilePath = Path.Combine(directory, "Entry.pug"),
                dFilePath = Path.Combine(directory, "D.pug");
            Dictionary<string, string> sources = CreateContextDependentCycleSources(directory);

            using StringReader entryReader = new(entrySource);

            ComposedTemplate result = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", entryFilePath),
                entryReader,
                document => new StringReader(sources[document.FilePath!])
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Circular template reference: B.pug -> A.pug -> D.pug -> B.pug"));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics[0].Document!.FilePath, Is.EqualTo(dFilePath));
                }
            );
        }

        [Test]
        public static void Compose_ShouldAllowCircularIncludeRemovedByInheritanceOverride()
        {
            string directory = Path.GetFullPath("ContextDependentCycle");
            Dictionary<string, string> sources = CreateContextDependentCycleSources(directory);
            List<string> openedSources = [];

            ComposedTemplate template = TemplateComposer.Compose
            (
                Path.Combine(directory, "D.pug"),
                document =>
                {
                    openedSources.Add(document.Name);
                    return new StringReader(sources[document.FilePath!]);
                }
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Tokens!.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo((string[]) ["p"]));
                    Assert.That(openedSources, Is.EqualTo((string[]) ["D.pug", "B.pug", "A.pug"]));
                }
            );
        }

        [TestCase("", false)]
        [TestCase("\n//- Leading comment\n", false)]
        [TestCase("\n//- Leading comment\nusing System.Text\n//- Header comment\n", false)]
        [TestCase("", true)]
        [TestCase("\n//- Leading comment\n", true)]
        [TestCase("\n//- Leading comment\nusing System.Text\n//- Header comment\n", true)]
        public static void Compose_ShouldReadTheEntireSourceBeforeReturning(string preamble, bool included)
        {
            string text = preamble + string.Concat(Enumerable.Repeat("p content\n", 2_000));

            using CountingTextReader source = new(text);
            using StringReader entry = new("include Child.pug");

            ComposedTemplate template = included
                ? TemplateComposer.Compose(new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")), entry, _ => source)
                : TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.CharactersRead, Is.EqualTo(text.Length));
                    Assert.That(template.Tokens!.OfType<TagToken>().Count(), Is.EqualTo(2_000));
                }
            );
        }

        [Test]
        public static void Compose_ShouldReadTheEntireInheritanceChainBeforeReturning()
        {
            string
                trailingContent = string.Concat(Enumerable.Repeat("p trailing\n", 2_000)),
                entryText = "extends Parent.pug\nblock content\n  p replacement\n" + trailingContent,
                parentText = "extends Root.pug\n" + trailingContent,
                rootText = "html\n  block content\n    p original\n" + trailingContent;

            using CountingTextReader
                entry = new(entryText),
                parent = new(parentText),
                root = new(rootText);

            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                entry,
                document => document.Name == "Parent.pug" ? parent : root
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.IsValid, Is.True);
                    Assert.That(entry.CharactersRead, Is.EqualTo(entryText.Length));
                    Assert.That(parent.CharactersRead, Is.EqualTo(parentText.Length));
                    Assert.That(root.CharactersRead, Is.EqualTo(rootText.Length));
                }
            );
        }

        [TestCase("")]
        [TestCase("\n//- Comment\n")]
        [TestCase("using System.Text")]
        [TestCase("using System.Text\n//- Comment\n")]
        public static void Compose_ShouldCompleteWhenThePreambleHasNoBody(string text)
        {
            using StringReader source = new(text);

            IReadOnlyList<Token> tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory).Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens[tokens.Count - 1], Is.TypeOf<EosToken>());
                    Assert.That(tokens.Count(static token => token is EosToken), Is.EqualTo(1));
                }
            );
        }

        [TestCase(false, "?", typeof(ErrorToken))]
        [TestCase(true, "?", typeof(ErrorToken))]
        [TestCase(false, "if", typeof(IfToken))]
        [TestCase(true, "if", typeof(IfToken))]
        public static void Compose_ShouldRetainBodyLexingErrors(bool included, string damaged, Type expectedType)
        {
            using StringReader
                source = new("p Before\n" + damaged + "\np After"),
                entry = new("include Child.pug");

            ComposedTemplate result = included
                ? TemplateComposer.Compose(new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")), entry, _ => source)
                : TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(tokens.Count(token => token.GetType() == expectedType), Is.EqualTo(1));
                    Assert.That(tokens.OfType<TagToken>().Count(), Is.EqualTo(2));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(result.Diagnostics[0].Location!.Value.Line, Is.EqualTo(2));
                }
            );
        }

        [Test]
        public static void Compose_InheritanceShouldRetainLexerDiagnostics()
        {
            SourceDocument entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            Dictionary<string, string> sources = new(StringComparer.Ordinal)
            {
                ["Middle.pug"] = "extends Layout.pug\nappend content\n  if\n    p Middle",
                ["Layout.pug"] = "main\n  if\n    p Layout\n  block content\n    p Replaced"
            };
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => sources.ContainsKey(document.Name))))
                .Returns((SourceDocument document) => new StringReader(sources[document.Name]));
            using StringReader entry = new("extends Middle.pug\nappend content\n  if\n    p Entry");

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(tokens.OfType<IfToken>().Select(static token => token.SourceSpan.Document!.Name), Is.EqualTo(new[] { "Layout.pug", "Middle.pug", "Entry.pug" }));
                    Assert.That(tokens.OfType<ErrorToken>(), Is.Empty);
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Document!.Name), Is.EqualTo(new[] { "Entry.pug", "Middle.pug", "Layout.pug" }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new SourceLocation?[] { new(3, 5), new(3, 5), new(2, 5) }));
                    Assert.That(result.Diagnostics.All(static diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Lexer && diagnostic.Severity is SourceDiagnosticSeverity.Error), Is.True);
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_UnknownBlockShouldLeaveTokensUnavailable(bool lexingFailure)
        {
            SourceDocument entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using StringReader entry = new("extends Layout.pug\nblock unknown\n  include Hidden.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => document.Name == "Layout.pug")))
                .Returns(() => new StringReader((lexingFailure ? "?\n" : "") + "block content\n  p Default"));

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.Diagnostics.Count(static diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Composition), Is.EqualTo(1));
                    Assert.That(result.Diagnostics.Count(static diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Lexer), Is.EqualTo(lexingFailure ? 1 : 0));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document!.Name), Is.EquivalentTo(new[] { "Entry.pug", "Layout.pug" }));
                }
            );
            sourceFactory.Verify(factory => factory(It.Is<SourceDocument>(document => document.Name == "Hidden.pug")), Times.Never);
        }

        [Test]
        [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The composer owns and disposes these readers; the test verifies that behavior.")]
        public static void Compose_ShouldDisposeOwnedSources()
        {
            string entryFilePath = Path.GetFullPath(FixtureFile("Includes", "OwnedSources", "Entry.pug"));

            TrackingTextReader
                entryReader = new(entryFilePath),
                childReader = new(FixtureFile("Includes", "OwnedSources", "Child.pug"));

            ComposedTemplate template = TemplateComposer.Compose(entryFilePath, document => document.FilePath == entryFilePath ? entryReader : childReader);
            Assert.That(template.IsValid, Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(entryReader.IsDisposed, Is.True);
                    Assert.That(childReader.IsDisposed, Is.True);
                }
            );
        }

        [Test]
        public static void Compose_ShouldLeaveCallerOwnedTextReaderOpen()
        {
            using TrackingTextReader source = new(FixtureFile("Includes", "EntryEnd", "Entry.pug"));

            ComposedTemplate template = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);

            Assert.That(template.IsValid, Is.True);
            Assert.That(source.IsDisposed, Is.False);
        }

        [TestCase("Includes", "MissingSource")]
        [TestCase("Includes", "CircularReferences")]
        [TestCase("Extends", "UnknownBlock")]
        [TestCase("Extends", "MissingParent")]
        [TestCase("Mixed", "IncludeExtendsCycle")]
        [TestCase("Mixed", "ExtendsIncludeCycle")]
        public static void Compose_ShouldDisposeAllOwnedSourcesOnFailure(string category, string fixture)
        {
            List<TrackingTextReader> readers = [];

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.IsAny<SourceDocument>()))
                .Returns<SourceDocument>
                (
                    document =>
                    {
                        TrackingTextReader reader = new(document.FilePath!);
                        readers.Add(reader);
                        return reader;
                    }
                );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(TemplateComposer.Compose(FixtureFile(category, fixture, "Entry.pug"), sourceFactory.Object).IsValid, Is.False);
                    Assert.That(readers, Is.Not.Empty);
                    Assert.That(readers.All(static reader => reader.IsDisposed), Is.True);
                }
            );
        }

        [Test]
        public static void Compose_ShouldLeaveCallerOwnedTextReaderOpenOnFailure()
        {
            using TrackingTextReader source = new(FixtureFile("Extends", "RootBlocks", "Entry.pug"));

            Assert.That(TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory).IsValid, Is.False);
            Assert.That(source.IsDisposed, Is.False);
        }

        [Test]
        public static void Compose_ShouldNotResolveIncludesInReplacedBlocks()
        {
            using StringReader source = new("extends Root.pug\nblock content\n  p Replacement\n");
            List<string> openedSources = [];
            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                source,
                document =>
                {
                    openedSources.Add(document.Name);
                    return new StringReader("block content\n  include Missing.pug\n");
                }
            );

            Assert.That(template.IsValid, Is.True);
            Assert.That(openedSources.Single(), Is.EqualTo("Root.pug"));
        }

        [Test]
        public static void Compose_ShouldRejectBlockWithoutInheritance()
        {
            string entryFilePath = FixtureFile("Extends", "RootBlocks", "Entry.pug");
            ComposedTemplate result = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("The \"block\" directive requires template inheritance."));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(result.Diagnostics[0].Document!.FilePath, Is.EqualTo(Path.GetFullPath(entryFilePath)));
                }
            );
        }

        [TestCase("p Before\nextends Base.pug\nblock content\n  p Default", 2, 1)]
        [TestCase("extends Base.pug\nextends Other.pug", 2, 1)]
        [TestCase("extends Base.pug\np Ignored\nextends Other.pug", 3, 1)]
        public static void Compose_ShouldReportMisplacedExtendsBeforeOpeningReferencedSources(string input, int line, int column)
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));

            using StringReader source = new(input);

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            ComposedTemplate result = TemplateComposer.Compose(document, source, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo(Properties.Resources.TemplateTokenReader_InvalidExtends));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(line, column)));
                    Assert.That(result.Diagnostics[0].Document, Is.SameAs(document));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase("include Missing.pug\nblock content\n  p Default", 2)]
        [TestCase("block content\n  p Default\ninclude Missing.pug", 1)]
        public static void Compose_ShouldRejectStandaloneBlockBeforeResolvingIncludes(string template, int blockLine)
        {
            using StringReader source = new(template);

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            SourceDocument entry = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            ComposedTemplate result = TemplateComposer.Compose(entry, source, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("The \"block\" directive requires template inheritance."));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(blockLine, 1)));
                    Assert.That(result.Diagnostics[0].Document, Is.SameAs(entry));
                    Assert.That(result.Dependencies, Is.EquivalentTo(new[] { new TemplateReference(entry) }));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public static void Compose_ShouldRejectIncludedBlocksWithoutTheirOwnInheritance(bool multipleBlocks, bool entryUsesInheritance)
        {
            string partial = "section\n  block content\n    p Default";
            if (multipleBlocks)
                partial += "\n  block footer\n    p Footer";

            Dictionary<string, string> sources = new(StringComparer.Ordinal)
            {
                ["Entry.pug"] = entryUsesInheritance
                    ? "extends Layout.pug\nblock content\n  include Partial.pug"
                    : "main\n  include Partial.pug",
                ["Layout.pug"] = "main\n  block content",
                ["Partial.pug"] = partial
            };

            ComposedTemplate result = TemplateComposer.Compose
            (
                Path.GetFullPath("Entry.pug"),
                document => new StringReader(sources[document.Name])
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("The \"block\" directive requires template inheritance."));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(result.Diagnostics[0].Document!.FilePath, Is.EqualTo(Path.GetFullPath("Partial.pug")));
                }
            );
        }

        [Test]
        public static void Compose_ShouldResolveMultipleBlocksInIncludedInheritanceChain()
        {
            using StringReader source = new("main\n  include Child.pug\n  p After");
            Dictionary<string, string> sources = new(StringComparer.Ordinal)
            {
                ["Child.pug"] = "extends Layout.pug\nblock heading\n  h1 Child heading\nblock content\n  p Child content",
                ["Layout.pug"] = "article\n  block heading\n    h1 Default heading\n  block content\n    p Default content\n  block footer\n    footer Default footer"
            };

            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                source,
                document => new StringReader(sources[document.Name])
            );

            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(template.Tokens!);

            Assert.That
            (
                output.ToString().TrimEnd('\n'),
                Is.EqualTo("main\n  article\n    h1 Child heading\n    p Child content\n    footer Default footer\n  p After")
            );
        }

        [TestCase("Extends", "PassThrough")]
        [TestCase("Extends", "DuplicateRootBlock")]
        [TestCase("Extends", "DuplicateOperation")]
        [TestCase("Extends", "DuplicateIntroducedBlock")]
        [TestCase("Extends", "LayerOperations")]
        [TestCase("Extends", "IndentedReplacement")]
        [TestCase("Extends", "NestedReplacement")]
        [TestCase("Extends", "EmptyBodies")]
        [TestCase("Extends", "DerivedContent")]
        [TestCase("Extends", "PreambleAndUsings")]
        [TestCase("Extends", "RenderedCommentPreamble")]
        [TestCase("Mixed", "IncludedExtends")]
        [TestCase("Mixed", "ExtendsIncludes")]
        public static void Compose_ShouldMatchExpectedPhysicalComposition(string category, string fixture)
        {
            Assert.That(Process(category, fixture), Is.EqualTo(ReadExpected(category, fixture, "Expected.pug")));
        }

        [TestCase("Extends", "PreambleAndUsings", TestName = "Compose_ShouldCollectUsingsSeparatedBySilentComments")]
        [TestCase("Extends", "RenderedCommentPreamble", TestName = "Compose_ShouldStopCollectingUsingsAfterRenderedComment")]
        [TestCase("Includes", "WhitespaceSeparatedUsings", TestName = "Compose_ShouldCollectUsingsSeparatedByWhitespace")]
        [TestCase("Mixed", "IncludedExtends", TestName = "Compose_ShouldCollectUsingsAcrossIncludeAndExtends")]
        public static void Compose_ShouldMatchExpectedPhysicalUsings(string category, string fixture)
        {
            Process(category, fixture, out string[] usings);

            Assert.That
            (
                usings,
                Is.EquivalentTo(File.ReadAllLines(Path.Combine(FixtureDirectory(category, fixture), "Expected.Usings.txt")))
            );
        }

        [Test]
        public static void Usings_ShouldBeScopedToOneComposition()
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

        [TestCase("Extends", "UnknownBlock", "Entry.pug")]
        [TestCase("Extends", "RemovedNestedBlock", "Entry.pug")]
        [TestCase("Extends", "InvalidExtendsHeader", "Entry.pug")]
        [TestCase("Extends", "NestedExtends", "Entry.pug")]
        [TestCase("Extends", "MissingParent", "Entry.pug")]
        [TestCase("Extends", "CircularSelf", "Entry.pug")]
        [TestCase("Extends", "CircularChain", "Second.pug")]
        [TestCase("Mixed", "IncludeExtendsCycle", "Child.pug")]
        [TestCase("Mixed", "ExtendsIncludeCycle", "Root.pug")]
        public static void Compose_ShouldRejectInvalidPhysicalComposition(string category, string fixture, string expectedDocument)
        {
            ComposedTemplate result = TemplateComposer.Compose(FixtureFile(category, fixture, "Entry.pug"), CompilationOptions.Default.SourceFactory);
            Assert.That(result.IsValid, Is.False);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo(ReadExpected(category, fixture, "Expected.Error.txt").TrimEnd('\n')));
                    Assert.That
                    (
                        result.Diagnostics[0].Document!.FilePath,
                        Is.EqualTo(Path.GetFullPath(Path.Combine(FixtureDirectory(category, fixture), expectedDocument)))
                    );
                }
            );
        }
    }
}
