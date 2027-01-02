/********************************************************************************
* TemplateComposerTests.Includes.cs                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Moq;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using CodeAnalysis;
    using Compilation;
    using Lexer;
    using TestUtilities;

    internal sealed partial class TemplateComposerTests
    {
        [Test]
        public static void Compose_ShouldInlineIncludedSourcesAtCurrentIndentation()
        {
            string
                entryFilePath = Path.Combine(TemplateComposerPugFilesDirectory, "Includes", "Pages", "Entry.pug"),
                expectedFilePath = Path.Combine(TemplateComposerPugFilesDirectory, "Includes", "Pages", "Expanded.pug");

            IReadOnlyList<Token> tokens = TemplateComposer.Compose
            (
                new CompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source(entryFilePath),
                    new DiagnosticBag()
                )
            ).Tokens!;

            string output = TokenWriter.Stringify(tokens);

            Assert.That(output, Is.EqualTo(File.ReadAllText(expectedFilePath).NormalizeLineEndings()));
        }

        [TestCase("article\ninclude blank\n  p Caller", 3)]
        [TestCase("main\n  include part\n\n    p Caller", 4)]
        [TestCase("include part.html\n  p Caller", 2)]
        [TestCase("include:plain(enabled=true) part.md\n  p Caller", 2)]
        public static void Compose_ShouldRejectIndentedIncludeBodyBeforeOpeningSource(string text, int line)
        {
            SourceDocument entry = Document("Entry.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = ComposeText(text, entry, sourceFactory.Object);
            Diagnostic diagnostic = result.Diagnostics.Single();

            Assert.That(result.IsValid, Is.False);
            Assert.That(diagnostic.Code, Is.EqualTo("PUG014"));
            Assert.That(diagnostic.Document, Is.SameAs(entry));
            Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(line, 1)));
            Assert.That(result.Tokens, Has.Exactly(1).TypeOf<ErrorToken>());
            sourceFactory.VerifyNoOtherCalls();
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

            IReadOnlyList<Token> tokens = TemplateComposer.Compose
            (
                new CompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source(entryFilePath),
                    new DiagnosticBag()
                )
            ).Tokens!;

            Assert.That
            (
                tokens.OfType<TagToken>().Select(static tag => tag.SourceSpan.Document),
                Is.EqualTo((SourceDocument[]) [entryDocument, childDocument, childDocument, entryDocument])
            );
        }

        [Test]
        public static void Compose_ShouldReplaceFilteredIncludeWithLiteralPipelessText()
        {
            string
                entryFilePath = FixtureFile("Includes", "FilteredInclude", "Entry.pug"),
                includedFilePath = Path.GetFullPath(FixtureFile("Includes", "FilteredInclude", "article.md"));

            IReadOnlyList<Token> tokens = TemplateComposer.Compose
            (
                new CompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source(entryFilePath),
                    new DiagnosticBag()
                )
            ).Tokens!;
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

            IReadOnlyList<Token> tokens = TemplateComposer.Compose
            (
                new CompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source(entryFilePath),
                    new DiagnosticBag()
                )
            ).Tokens!;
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

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(includedDocument))
                .Returns(() => new StringReader("content\n"));

            ComposedTemplate result = ComposeText
            (
                "include Partial.txt",
                entryDocument,
                sourceFactory.Object
            );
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

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => sources.ContainsKey(document.Name))))
                .Returns((SourceDocument document) => new StringReader(sources[document.Name]));

            ComposedTemplate template = ComposeText
            (
                "main\n  include Middle.pug\n  p After",
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                sourceFactory.Object
            );

            string output = TokenWriter.Stringify(template.Tokens!);

            Assert.That(output.TrimEnd('\n'), Is.EqualTo("main\n  section\n    p Nested\n  p After"));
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

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => sources.ContainsKey(document.Name))))
                .Returns((SourceDocument document) => new StringReader(sources[document.Name]));

            ComposedTemplate template = ComposeText
            (
                "main\n  include Child.pug\n  section\n    include Child.pug\n  include Child.pug\ninclude Child.pug\np After",
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                sourceFactory.Object
            );

            string output = TokenWriter.Stringify(template.Tokens!);

            Assert.That
            (
                output.TrimEnd('\n'),
                Is.EqualTo("main\n  article\n    div\n      p Nested\n  section\n    article\n      div\n        p Nested\n  article\n    div\n      p Nested\narticle\n  div\n    p Nested\np After")
            );
        }

        [TestCase("include Partial.txt")]
        [TestCase("include:plain Partial.pug")]
        public static void Compose_ShouldKeepDoctypeTextInLiteralInclude(string directive)
        {
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Returns(() => new StringReader("doctype xml\nimg Body"));

            ComposedTemplate result = ComposeText
            (
                directive,
                Document("Entry.pug"),
                sourceFactory.Object
            );
            Assert.That(result.IsValid, Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.DeclaredDoctype, Is.Null);
                    Assert.That(result.Tokens!.OfType<DoctypeToken>(), Is.Empty);
                    Assert.That(((LiteralExpressionSyntax) result.Tokens!.OfType<TextInterpolationToken>().Single().Expression.Syntax).Token.ValueText, Is.EqualTo("doctype xml\nimg Body"));
                }
            );
            sourceFactory.Verify(factory => factory(It.IsAny<SourceDocument>()), Times.Once);
        }
    }
}
