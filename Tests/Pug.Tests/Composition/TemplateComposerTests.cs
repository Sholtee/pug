/********************************************************************************
* TemplateComposerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using Moq;
using Moq.Protected;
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
        private static Mock<TextReader> CreateReaderMock(TextReader source, MockRepository? mocks = null)
        {
            Mock<TextReader> reader = mocks?.Create<TextReader>() ?? new(MockBehavior.Strict);
            reader
                .Setup(mock => mock.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns((char[] buffer, int index, int count) => source.Read(buffer, index, count));
            reader.Protected().Setup("Dispose", true, true);

            return reader;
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

        private static ComposedTemplate ComposeLiteralFailure(string directive, out SourceDocument entryDocument, out SourceDocument includedDocument)
        {
            string entryFilePath = Path.GetFullPath(Path.Combine("Templates", "Entry.pug"));
            SourceDocument included = new("article.md", Path.GetFullPath(Path.Combine("Templates", "article.md")));
            entryDocument = new SourceDocument("Entry.pug", entryFilePath);
            includedDocument = included;

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(included)).Throws<IOException>();
            using StringReader entry = new($"{directive} article.md");

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);
            sourceFactory.Verify(factory => factory(included), Times.Once);
            sourceFactory.VerifyNoOtherCalls();

            return result;
        }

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
        public static void Compose_ShouldEndWithSingleEndOfSourceToken()
        {
            string entryFilePath = FixtureFile("Includes", "EntryEnd", "Entry.pug");
            ComposedTemplate template = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Tokens![template.Tokens!.Count - 1], Is.TypeOf<EosToken>());
                    Assert.That(template.Tokens!.Count(static token => token is EosToken), Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void Compose_ShouldRetainPhysicalEntryDocumentOnAllTokens()
        {
            string entryFilePath = FixtureFile("Includes", "EntryEnd", "Entry.pug");
            IReadOnlyList<Token> tokens = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory).Tokens!;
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

        [Test]
        public static void Compose_ShouldStopForCanceledToken()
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
                expectedFilePath = Path.Combine(TemplateComposerPugFilesDirectory, "Includes", "Pages", "Expanded.pug");

            IReadOnlyList<Token> tokens = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory).Tokens!;

            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(tokens);

            Assert.That(output.ToString(), Is.EqualTo(File.ReadAllText(expectedFilePath).NormalizeLineEndings()));
        }

        [Test]
        public static void Compose_ShouldRetainIncludedSourceDocuments()
        {
            string
                entryFilePath = Path.Combine(TemplateComposerPugFilesDirectory, "Includes", "Pages", "Entry.pug"),
                childFilePath = Path.Combine(TemplateComposerPugFilesDirectory, "Includes", "Shared", "Child.pug");
            SourceDocument
                entryDocument = new(Path.GetFileName(entryFilePath), Path.GetFullPath(entryFilePath)),
                childDocument = new(Path.GetFileName(childFilePath), Path.GetFullPath(childFilePath));

            IReadOnlyList<Token> tokens = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory).Tokens!;

            Assert.That
            (
                tokens.OfType<TagToken>().Select(static tag => tag.SourceSpan.Document),
                Is.EqualTo((SourceDocument[]) [entryDocument, childDocument, childDocument, entryDocument])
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
        public static void Compose_ShouldResolveReferencePathExtensions(string directive, string referencePath, string expectedPath, bool absolute)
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
        public static void Compose_ShouldFailForExtensionlessIncludeWhenPugFileIsMissing()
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
        public static void Compose_ShouldReportExtensionlessSelfReferenceCycle(string source)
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
        public static void Compose_ShouldReplaceFilteredIncludeWithLiteralPipelessText()
        {
            string
                entryFilePath = FixtureFile("Includes", "FilteredInclude", "Entry.pug"),
                includedFilePath = Path.GetFullPath(FixtureFile("Includes", "FilteredInclude", "article.md"));

            IReadOnlyList<Token> tokens = TemplateComposer.Compose(entryFilePath, CompilationOptions.Default.SourceFactory).Tokens!;
            TextInterpolationToken interpolation = tokens.OfType<TextInterpolationToken>().Single();
            LiteralExpressionSyntax literal = (LiteralExpressionSyntax) interpolation.Expression.Syntax;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.OfType<FilteredIncludeToken>().Single().Value, Is.EqualTo("markdown"));
                    Assert.That(tokens.Any(static token => token is IncludePathToken), Is.False);
                    Assert.That(tokens.OfType<StartPipelessTextToken>().Count(), Is.EqualTo(1));
                    Assert.That(literal.Token.ValueText, Is.EqualTo(File.ReadAllText(includedFilePath)));
                    Assert.That(interpolation.MustEscape, Is.True);
                }
            );
        }

        // The synthetic pipeless boundary belongs to the entry directive, while the literal content belongs to the included file.
        [Test]
        public static void Compose_ShouldRetainFilteredIncludeMappedLocations()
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

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(pipelessText.SourceSpan.Document, Is.EqualTo(entryDocument));
                    Assert.That(pipelessText.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 18)));
                    Assert.That(pipelessText.SourceSpan.End, Is.EqualTo(new SourceLocation(1, 28)));
                    Assert.That(interpolation.SourceSpan.Document, Is.EqualTo(includedDocument));
                    Assert.That(interpolation.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(interpolation.SourceSpan.End, Is.EqualTo(new SourceLocation(4, 1)));
                }
            );
        }

        [Test]
        public static void Compose_ShouldRetainRawIncludeLiteralSourceLocation()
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
                }
            );
        }

        [Test]
        public static void Compose_ShouldTrackRawIncludeAsLiteralDependency()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                includedDocument = new("Partial.txt", Path.GetFullPath("Partial.txt"));
            using StringReader entry = new("include Partial.txt");

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, _ => new StringReader("content"));

            Assert.That(result.Dependencies, Does.Contain(new TemplateReference(includedDocument, isLiteral: true)));
        }

        [TestCase("include:markdown(breaks=true)", 31)]
        [TestCase("include", 1)]
        public static void Compose_ShouldReportLiteralIncludeFailureAtDirective(string directive, int column)
        {
            ComposedTemplate result = ComposeLiteralFailure(directive, out SourceDocument entryDocument, out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Failed to resolve included template \"article.md\"."));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(entryDocument));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                }
            );
        }

        [TestCase("include:markdown(breaks=true)")]
        [TestCase("include")]
        public static void Compose_ShouldTrackFailedLiteralIncludeDependency(string directive)
        {
            ComposedTemplate result = ComposeLiteralFailure(directive, out _, out SourceDocument includedDocument);

            Assert.That(result.Dependencies, Does.Contain(new TemplateReference(includedDocument, isLiteral: true)));
        }

        [Test]
        public static void Compose_ShouldNormalizeUsingsWithoutDuplicates()
        {
            ComposedTemplate template = TemplateComposer.Compose(FixtureFile("Includes", "DistinctUsings", "Entry.pug"), CompilationOptions.Default.SourceFactory);

            IReadOnlyList<Token> tokens = template.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings.Select(static @using => @using.ToFullString()), Is.EquivalentTo((string[]) ["System.Text", "System.Collections.Generic", "System.IO"]));
                    Assert.That(tokens.Any(static token => token is UsingToken), Is.False);
                }
            );
        }

        // The nested fragment can begin directly or through inheritance; neither path may leak indentation into the entry's following sibling.
        [TestCase("include Leaf.pug")]
        [TestCase("extends Layout.pug\nblock content\n  include Leaf.pug")]
        public static void Compose_ShouldPreserveSiblingIndentationAfterLeadingNestedInclude(string middle)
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

        // The same composed child is inserted at several parent depths, so every insertion must rebase from the child's original indentation.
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

        // Nested block operations share layout boundaries; their emitted bodies must not absorb content that follows the outer block.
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

        // The separator after nested replacement belongs to the outer layout boundary rather than to the replacement source.
        [Test]
        public static void Compose_ShouldRetainOuterBoundarySourceAfterNestedEmission()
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
        public static void Compose_ShouldReportEntrySourceFailure()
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
        public static void Compose_ShouldReportEmptyEntryPathResolutionFailure()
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
        public static void Compose_ShouldReportRelativeReferenceWithoutSourcePathAtDirective(string input, string message, int column)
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
        public static void Compose_ShouldReportReferencedSourceFailureAtDirective()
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
        public static void Compose_ShouldReportCircularReferenceChain()
        {
            string
                entryFilePath = Path.GetFullPath(FixtureFile("Includes", "CircularReferences", "Entry.pug")),
                childFilePath = Path.GetFullPath(FixtureFile("Includes", "CircularReferences", "Child.pug"));
            SourceDocument
                entryDocument = new("Entry.pug", entryFilePath),
                childDocument = new("Child.pug", childFilePath);

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(entryDocument)).Returns(() => File.OpenText(entryFilePath));
            sourceFactory.Setup(factory => factory(childDocument)).Returns(() => File.OpenText(childFilePath));

            ComposedTemplate result = TemplateComposer.Compose(entryFilePath, sourceFactory.Object);
            Assert.That(result.IsValid, Is.False);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Circular template reference: Entry.pug -> Child.pug -> Entry.pug"));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(childDocument));
                }
            );

            sourceFactory.Verify(factory => factory(entryDocument), Times.Once);
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Repeated operations must not traverse the same self-reference twice or duplicate its diagnostic.
        [Test]
        public static void Compose_ShouldNotDuplicateCycleDiagnosticForRepeatedBlockOperations()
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

        // Repeated operations must preserve the original parent failure instead of replacing it with downstream block errors.
        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldNotHideParentFailureWithRepeatedBlockOperations(bool lexingFailure)
        {
            SourceDocument entry = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            SourceDocument parent = new("Parent.pug", Path.GetFullPath("Parent.pug"));
            using StringReader reader = new("extends Parent.pug\nblock content\n  p First\nblock content\n  p Second");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            if (lexingFailure)
                sourceFactory.Setup(factory => factory(parent)).Returns(() => new StringReader("p(\n"));
            else
                sourceFactory.Setup(factory => factory(parent)).Throws<IOException>();

            ComposedTemplate result = TemplateComposer.Compose
            (
                entry,
                reader,
                sourceFactory.Object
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
            sourceFactory.Verify(factory => factory(parent), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldReportSourceProviderFailureAtReferringDirective()
        {
            SourceDocument entry = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using StringReader reader = new("extends Parent.pug\nblock content\n  p First\nblock content\n  p Second");
            SourceException providerError = new("Provider failed", new SourceLocation(2, 3), new SourceDocument("Parent.pug"));
            SourceDocument parent = new("Parent.pug", Path.GetFullPath("Parent.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(parent)).Throws(providerError);

            ComposedTemplate result = TemplateComposer.Compose(entry, reader, sourceFactory.Object);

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
            sourceFactory.Verify(factory => factory(parent), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // B is safe below D's override but cyclic as a separate include; traversal order must not let the earlier context hide the cycle.
        [TestCase("include D.pug\ninclude B.pug\n")]
        [TestCase("include B.pug\ninclude D.pug\n")]
        public static void Compose_ShouldRejectContextDependentCycle(string entrySource)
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

        // D replaces B's block before includes expand, so the apparent back-edge from B to D is dead content.
        [Test]
        public static void Compose_ShouldNotResolveOverriddenCircularInclude()
        {
            string directory = Path.GetFullPath("ContextDependentCycle");
            Dictionary<string, string> sources = CreateContextDependentCycleSources(directory);
            SourceDocument
                dDocument = new("D.pug", Path.Combine(directory, "D.pug")),
                bDocument = new("B.pug", Path.Combine(directory, "B.pug")),
                aDocument = new("A.pug", Path.Combine(directory, "A.pug"));
            MockSequence sequence = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.InSequence(sequence).Setup(factory => factory(dDocument)).Returns(() => new StringReader(sources[dDocument.FilePath!]));
            sourceFactory.InSequence(sequence).Setup(factory => factory(bDocument)).Returns(() => new StringReader(sources[bDocument.FilePath!]));
            sourceFactory.InSequence(sequence).Setup(factory => factory(aDocument)).Returns(() => new StringReader(sources[aDocument.FilePath!]));

            ComposedTemplate template = TemplateComposer.Compose
            (
                Path.Combine(directory, "D.pug"),
                sourceFactory.Object
            );

            Assert.That(template.Tokens!.OfType<TagToken>().Select(static tag => tag.Value), Is.EqualTo((string[]) ["p"]));
            sourceFactory.Verify(factory => factory(dDocument), Times.Once);
            sourceFactory.Verify(factory => factory(bDocument), Times.Once);
            sourceFactory.Verify(factory => factory(aDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // The body exceeds the reader's look-ahead buffer, exposing any return before tokenization has forced end-of-source.
        [TestCase("", false)]
        [TestCase("\n//- Leading comment\n", false)]
        [TestCase("\n//- Leading comment\nusing System.Text\n//- Header comment\n", false)]
        [TestCase("", true)]
        [TestCase("\n//- Leading comment\n", true)]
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

            ComposedTemplate template = included
                ? TemplateComposer.Compose(new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")), entry, sourceFactory.Object)
                : TemplateComposer.Compose(null, sourceReader.Object, sourceFactory.Object);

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
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                entry.Object,
                sourceFactory.Object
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
        public static void Compose_ShouldRetainTokenStreamWithBodyLexingErrors(bool included, string damaged, Type expectedType)
        {
            using StringReader
                source = new("p Before\n" + damaged + "\np After"),
                entry = new("include Child.pug");
            SourceDocument childDocument = new("Child.pug", Path.GetFullPath("Child.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            if (included)
                sourceFactory.Setup(factory => factory(childDocument)).Returns(source);

            ComposedTemplate result = included
                ? TemplateComposer.Compose(new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")), entry, sourceFactory.Object)
                : TemplateComposer.Compose(null, source, sourceFactory.Object);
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
            if (included)
                sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Each layer contains a recoverable damaged if-token; inheritance must retain all surviving tokens and layer diagnostics.
        [Test]
        public static void Compose_ShouldRetainInheritanceLexerDiagnostics()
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
        public static void Compose_ShouldResolveFollowingIncludeAfterBodyLexingError(bool included)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                childDocument = new("Child.pug", Path.GetFullPath("Child.pug")),
                leafDocument = new("Leaf.pug", Path.GetFullPath("Leaf.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(leafDocument)).Returns(() => new StringReader("em Leaf"));

            if (included)
                sourceFactory.Setup(factory => factory(childDocument)).Returns(() => new StringReader("section\n  ?\n  include Leaf.pug\n  p After"));

            using StringReader entry = new
            (
                included
                    ? "main\n  include Child.pug\n  footer End"
                    : "main\n  section\n    ?\n    include Leaf.pug\n    p After\n  footer End"
            );

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            SourceDiagnostic diagnostic = result.Diagnostics.Single();
            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output.ToString(), Is.EqualTo("main\n  section\n    __ERROR__\n    em Leaf\n    p After\n  footer End\n"));
                    Assert.That(tokens.OfType<IncludeToken>(), Is.Empty);
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(diagnostic.Document, Is.EqualTo(included ? childDocument : entryDocument));
                    Assert.That(diagnostic.Location, Is.EqualTo(included ? new SourceLocation(2, 3) : new SourceLocation(3, 5)));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                }
            );
            sourceFactory.Verify(factory => factory(leafDocument), Times.Once);

            if (included)
                sourceFactory.Verify(factory => factory(childDocument), Times.Once);

            sourceFactory.VerifyNoOtherCalls();
        }

        // Both layout targets receive the same damaged layer body; copying tokens must not duplicate its source diagnostic.
        [TestCase("block", "header\n  article\n    __ERROR__\n    em Recovered\nmain\n  section\n    article\n      __ERROR__\n      em Recovered\nfooter\n")]
        [TestCase("append", "header\n  p Header\n  article\n    __ERROR__\n    em Recovered\nmain\n  section\n    p Main\n    article\n      __ERROR__\n      em Recovered\nfooter\n")]
        [TestCase("prepend", "header\n  article\n    __ERROR__\n    em Recovered\n  p Header\nmain\n  section\n    article\n      __ERROR__\n      em Recovered\n    p Main\nfooter\n")]
        public static void Compose_ShouldReportSingleLexerDiagnosticForRepeatedInheritanceTargets(string operation, string expected)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                layoutDocument = new("Layout.pug", Path.GetFullPath("Layout.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(layoutDocument))
                .Returns(() => new StringReader("header\n  block content\n    p Header\nmain\n  section\n    block content\n      p Main\nfooter"));
            using StringReader entry = new($"extends Layout.pug\n{operation} content\n  article\n    ?\n    em Recovered");

            ComposedTemplate result = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;
            SourceDiagnostic diagnostic = result.Diagnostics.Single();
            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(output.ToString(), Is.EqualTo(expected));
                    Assert.That(tokens.OfType<ErrorToken>().Select(static token => token.SourceSpan.Document), Is.EqualTo(new[] { entryDocument, entryDocument }));
                    Assert.That(tokens.OfType<ErrorToken>().Select(static token => token.SourceSpan.Start), Is.EqualTo(new[] { new SourceLocation(4, 5), new SourceLocation(4, 5) }));
                    Assert.That(tokens.OfType<IndentToken>().Count(), Is.EqualTo(tokens.OfType<OutdentToken>().Count()));
                    Assert.That(tokens.OfType<EosToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                    Assert.That(diagnostic.Document, Is.EqualTo(entryDocument));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(4, 5)));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                }
            );
            sourceFactory.Verify(factory => factory(layoutDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Failing to apply the unknown block invalidates the boundary before the include in that block can be resolved.
        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldLeaveTokensUnavailableForUnknownBlock(bool lexingFailure)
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
        public static void Compose_ShouldDisposeOwnedSources()
        {
            string
                entryFilePath = Path.GetFullPath(FixtureFile("Includes", "OwnedSources", "Entry.pug")),
                childFilePath = Path.GetFullPath(FixtureFile("Includes", "OwnedSources", "Child.pug"));
            SourceDocument
                entryDocument = new("Entry.pug", entryFilePath),
                childDocument = new("Child.pug", childFilePath);
            using StringReader
                entrySource = new(File.ReadAllText(entryFilePath)),
                childSource = new(File.ReadAllText(childFilePath));
            Mock<TextReader>
                entryReader = CreateReaderMock(entrySource),
                childReader = CreateReaderMock(childSource);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(entryDocument)).Returns(entryReader.Object);
            sourceFactory.Setup(factory => factory(childDocument)).Returns(childReader.Object);

            ComposedTemplate template = TemplateComposer.Compose(entryFilePath, sourceFactory.Object);
            Assert.That(template.IsValid, Is.True);

            entryReader.Protected().Verify("Dispose", Times.Once(), true, true);
            childReader.Protected().Verify("Dispose", Times.Once(), true, true);
            sourceFactory.Verify(factory => factory(entryDocument), Times.Once);
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
        }

        [Test]
        public static void Compose_ShouldLeaveCallerOwnedReaderOpen()
        {
            using StringReader source = new(File.ReadAllText(FixtureFile("Includes", "EntryEnd", "Entry.pug")));
            Mock<TextReader> reader = CreateReaderMock(source);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate template = TemplateComposer.Compose(null, reader.Object, sourceFactory.Object);

            Assert.That(template.IsValid, Is.True);
            reader.Protected().Verify("Dispose", Times.Never(), true, true);
        }

        [TestCase("Includes", "MissingSource")]
        [TestCase("Includes", "CircularReferences")]
        [TestCase("Extends", "UnknownBlock")]
        [TestCase("Extends", "MissingParent")]
        [TestCase("Mixed", "IncludeExtendsCycle")]
        [TestCase("Mixed", "ExtendsIncludeCycle")]
        public static void Compose_ShouldDisposeOwnedSourcesOnFailure(string category, string fixture)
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
                        reader.Protected().Setup("Dispose", true, true).Callback(source.Dispose).Verifiable();
                        return reader.Object;
                    }
                )
                .Verifiable();

            Assert.That(TemplateComposer.Compose(FixtureFile(category, fixture, "Entry.pug"), sourceFactory.Object).IsValid, Is.False);
            mocks.Verify();
        }

        [Test]
        public static void Compose_ShouldLeaveCallerOwnedReaderOpenOnFailure()
        {
            using StringReader source = new(File.ReadAllText(FixtureFile("Extends", "RootBlocks", "Entry.pug")));
            Mock<TextReader> reader = CreateReaderMock(source);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            Assert.That(TemplateComposer.Compose(null, reader.Object, sourceFactory.Object).IsValid, Is.False);
            reader.Protected().Verify("Dispose", Times.Never(), true, true);
        }

        [Test]
        public static void Compose_ShouldNotResolveIncludesInReplacedBlocks()
        {
            SourceDocument rootDocument = new("Root.pug", Path.GetFullPath("Root.pug"));
            using StringReader source = new("extends Root.pug\nblock content\n  p Replacement\n");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(rootDocument))
                .Returns(() => new StringReader("block content\n  include Missing.pug\n"));
            ComposedTemplate template = TemplateComposer.Compose
            (
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                source,
                sourceFactory.Object
            );

            Assert.That(template.IsValid, Is.True);
            sourceFactory.Verify(factory => factory(rootDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldRejectStandaloneBlock()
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
        public static void Compose_ShouldStopBeforeOpeningReferencesForMisplacedExtends(string input, int line, int column)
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

        // An included fragment is its own composition boundary, so its blocks require local inheritance even when the entry extends a layout.
        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public static void Compose_ShouldRequireLocalInheritanceForIncludedBlocks(bool multipleBlocks, bool entryUsesInheritance)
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
        public static void Compose_ShouldResolveMultipleBlocksInIncludedInheritance()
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
        [TestCase("Mixed", "IncludedExtends", TestName = "Compose_ShouldCollectUsingsAcrossIncludedInheritance")]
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
        public static void Compose_ShouldScopeUsingsToOneComposition()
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
        public static void Compose_ShouldReportExpectedInvalidPhysicalCompositionDiagnostic(string category, string fixture, string expectedDocument)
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
