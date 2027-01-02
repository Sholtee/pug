/********************************************************************************
* TemplateComposerTests.Inheritance.cs                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Moq;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using CodeAnalysis;
    using Compilation;
    using Lexer;

    internal sealed partial class TemplateComposerTests
    {
        #region Private
        private static Dictionary<string, string> CreateContextDependentCycleSources(string directory) => new()
        {
            [Path.Combine(directory, "A.pug")] = "block content\n  p default\n",
            [Path.Combine(directory, "B.pug")] = "extends A.pug\nblock content\n  include D.pug\n",
            [Path.Combine(directory, "D.pug")] = "extends B.pug\nblock content\n  p safe\n"
        };
        #endregion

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

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => sources.ContainsKey(document.FilePath!))))
                .Returns((SourceDocument document) => new StringReader(sources[document.FilePath!]));

            ComposedTemplate result = ComposeText
            (
                entrySource,
                new SourceDocument("Entry.pug", entryFilePath),
                sourceFactory.Object
            );

            Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Code, Is.EqualTo("PUG019"));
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
                new CompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source
                    (
                        Path.Combine(directory, "D.pug")
                    ),
                    new DiagnosticBag()
                )
            );

            Assert.That(template.IsValid, Is.True);
            Assert.That(WriteTokens(template), Is.EqualTo("p safe"));
            sourceFactory.Verify(factory => factory(dDocument), Times.Once);
            sourceFactory.Verify(factory => factory(bDocument), Times.Once);
            sourceFactory.Verify(factory => factory(aDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase("p Before\nextends Base.pug\nblock content\n  p Default", 2, 1)]
        [TestCase("extends Base.pug\nextends Other.pug", 2, 1)]
        [TestCase("extends Base.pug\np Ignored\nextends Other.pug", 3, 1)]
        public static void Compose_ShouldStopBeforeOpeningReferencesForMisplacedExtends(string input, int line, int column)
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));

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
                    Assert.That(result.Tokens, Is.Null);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo(Properties.Resources.TemplateTokenReader_InvalidExtends));
                    Assert.That(result.Diagnostics[0].Code, Is.EqualTo("PUG023"));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(line, column)));
                    Assert.That(result.Diagnostics[0].Document, Is.SameAs(document));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        // An included fragment is its own composition boundary, so its blocks require local inheritance even when the entry extends a layout.
        [Test]
        public static void Compose_ShouldRequireLocalInheritanceForIncludedBlocks([Values] bool entryUsesInheritance)
        {
            const string c_partial = "section\n  block content\n    p Default\n  block footer\n    p Footer";

            Dictionary<string, string> sources = new(StringComparer.Ordinal)
            {
                ["Entry.pug"] = entryUsesInheritance
                    ? "extends Layout.pug\nblock content\n  include Partial.pug"
                    : "main\n  include Partial.pug",
                ["Layout.pug"] = "main\n  block content",
                ["Partial.pug"] = c_partial
            };

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => sources.ContainsKey(document.Name))))
                .Returns((SourceDocument document) => new StringReader(sources[document.Name]));

            ComposedTemplate result = TemplateComposer.Compose
            (
                new CompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source
                    (
                        Path.GetFullPath("Entry.pug")
                    ),
                    new DiagnosticBag()
                )
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens, Is.Not.Null);
                    Assert.That(result.Tokens!.OfType<ErrorToken>().Count(), Is.EqualTo(2));
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(2));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Message), Has.All.EqualTo("The \"block\" directive requires template inheritance."));
                    Assert.That
                    (
                        result.Diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo
                        (
                            new SourceLocation?[]
                            {
                                new SourceLocation(2, 3),
                                new SourceLocation(4, 3)
                            }
                        )
                    );
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Document!.FilePath), Has.All.EqualTo(Path.GetFullPath("Partial.pug")));
                }
            );
        }

        [Test]
        public static void Compose_ShouldResolveMultipleBlocksInIncludedInheritance()
        {
            Dictionary<string, string> sources = new(StringComparer.Ordinal)
            {
                ["Child.pug"] = "extends Layout.pug\nblock heading\n  h1 Child heading\nblock content\n  p Child content",
                ["Layout.pug"] = "article\n  block heading\n    h1 Default heading\n  block content\n    p Default content\n  block footer\n    footer Default footer"
            };

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(document => sources.ContainsKey(document.Name))))
                .Returns((SourceDocument document) => new StringReader(sources[document.Name]));

            ComposedTemplate template = ComposeText
            (
                "main\n  include Child.pug\n  p After",
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug")),
                sourceFactory.Object
            );

            string output = TokenWriter.Stringify(template.Tokens!);

            Assert.That
            (
                output.TrimEnd('\n'),
                Is.EqualTo("main\n  article\n    h1 Child heading\n    p Child content\n    footer Default footer\n  p After")
            );
        }

        [TestCase("Extends", "LayerOperations")]
        [TestCase("Mixed", "ExtendsIncludes")]
        public static void Compose_ShouldApplyPhysicalInheritance(string category, string fixture)
        {
            ComposedTemplate template = ComposeFixture(category, fixture);

            Assert.That(TokenWriter.Stringify(template.Tokens!), Is.EqualTo(ReadExpected(category, fixture, "Expected.pug")));
        }

        [TestCase("Extends", "CircularChain", "Second.pug")]
        [TestCase("Mixed", "IncludeExtendsCycle", "Child.pug")]
        [TestCase("Mixed", "ExtendsIncludeCycle", "Root.pug")]
        public static void Compose_ShouldReportPhysicalReferenceCycle(string category, string fixture, string expectedDocument)
        {
            ComposedTemplate result = TemplateComposer.Compose
            (
                new CompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source
                    (
                        FixtureFile(category, fixture, "Entry.pug")
                    ),
                    new DiagnosticBag()
                )
            );
            Diagnostic diagnostic = result.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG019"));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(diagnostic.Message, Is.EqualTo(ReadExpected(category, fixture, "Expected.Error.txt").TrimEnd('\n')));
                    Assert.That
                    (
                        diagnostic.Document!.FilePath,
                        Is.EqualTo(Path.GetFullPath(Path.Combine(FixtureDirectory(category, fixture), expectedDocument)))
                    );
                }
            );
        }

        [Test]
        public static void Compose_ShouldReportNestedExtendsAtItsSource()
        {
            SourceDocument entry = Document("Entry.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = ComposeText("main\n  extends Base.pug", entry, sourceFactory.Object);
            Diagnostic diagnostic = result.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(diagnostic.Message, Is.EqualTo("The \"extends\" directive must appear at the template's top level."));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Document, Is.SameAs(entry));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(2, 3)));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }
    }
}
