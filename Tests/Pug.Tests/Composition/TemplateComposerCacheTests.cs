/********************************************************************************
* TemplateComposerCacheTests.cs                                                 *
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
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TemplateComposerCacheTests
    {
        #region Private
        private static SourceDocument Document(string name) => new
        (
            name,
            Path.GetFullPath
            (
                Path.Combine("CompositionCache", name)
            )
        );

        private static ComposedTemplate Compose(string source, TemplateCompositionCache cache, Func<SourceDocument, TextReader> sourceFactory, string name = "Entry.pug")
        {
            ComposedTemplate result = ComposeResult(source, cache, sourceFactory, name);
            Assert.That(result.IsValid, Is.True);
            return result;
        }

        private static ComposedTemplate ComposeResult(string source, TemplateCompositionCache cache, Func<SourceDocument, TextReader> sourceFactory, string name = "Entry.pug")
        {
            using StringReader reader = new(source);
            return TemplateComposer.Compose(Document(name), reader, sourceFactory, cache, new DiagnosticBag());
        }

        private static string WriteTokens(ComposedTemplate template) => TokenWriter.Stringify(template.Tokens!).TrimEnd('\n');
        #endregion

        [TestCase("include Shared.pug\ninclude Shared.pug")]
        [TestCase("include Shared\ninclude Shared.pug")]
        public static void Compose_ShouldReadRepeatedEquivalentIncludesOnce(string source)
        {
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("span Shared"));

            ComposedTemplate template = Compose
            (
                source,
                new TemplateCompositionCache(),
                sourceFactory.Object
            );

            Assert.That(WriteTokens(template), Is.EqualTo("span Shared\nspan Shared"));
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        // Entry documents bypass the cache while referenced fragments remain reusable between compositions.
        [Test]
        public static void Compose_ShouldReloadOnlyEntrySourceAcrossSuccessiveCompositions()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .SetupSequence(factory => factory(Document("Entry.pug")))
                .Returns(() => new StringReader("p First\ninclude Shared.pug"))
                .Returns(() => new StringReader("article Second\ninclude Shared.pug"));
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("span Shared"));

            ComposedTemplate
                first = TemplateComposer.Compose(Document("Entry.pug"), sourceFactory.Object, cache, new DiagnosticBag(), null, default),
                second = TemplateComposer.Compose(Document("Entry.pug"), sourceFactory.Object, cache, new DiagnosticBag(), null, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(WriteTokens(first), Is.EqualTo("p First\nspan Shared"));
                    Assert.That(WriteTokens(second), Is.EqualTo("article Second\nspan Shared"));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Entry.pug")), Times.Exactly(2));
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        [Test]
        public static void Compose_ShouldRetainCompleteDependencySetWhenReusingTransitiveFragment()
        {
            TemplateCompositionCache cache = new();
            Dictionary<string, string> sources = new()
            {
                ["Entry.pug"] = "include Child.pug\ninclude Child.pug",
                ["Child.pug"] = "extends Layout.pug\nblock content\n  include Leaf.pug",
                ["Layout.pug"] = "article\n  block content\n    p Default",
                ["Leaf.pug"] = "span Shared"
            };

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            foreach (KeyValuePair<string, string> source in sources)
                sourceFactory
                    .Setup(factory => factory(Document(source.Key)))
                    .Returns(() => new StringReader(source.Value));

            string[] expectedObservations = ["Entry.pug", "Child.pug", "Layout.pug", "Leaf.pug"];

            for (int iteration = 0; iteration < 2; iteration++)
            {
                ComposedTemplate result = TemplateComposer.Compose(Document("Entry.pug"), sourceFactory.Object, cache, new DiagnosticBag(), null, default);

                Assert.Multiple
                (
                    () =>
                    {
                        Assert.That(WriteTokens(result), Is.EqualTo("article\n  span Shared\narticle\n  span Shared"));
                        Assert.That(result.Dependencies.Select(static dependency => dependency.Document!.Name), Is.EquivalentTo(expectedObservations));
                    }
                );
            }

            foreach (string name in expectedObservations)
                sourceFactory.Verify(factory => factory(Document(name)), Times.Exactly(name == "Entry.pug" ? 2 : 1));
        }

        [TestCase(false, "include:raw")]
        [TestCase(true, "include:raw")]
        [TestCase(false, "include")]
        [TestCase(true, "include")]
        public static void Compose_ShouldReuseLiteralIncludeContentAcrossEntries(bool transitive, string directive)
        {
            TemplateCompositionCache cache = new();

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Child.pug")))
                .Returns(() => new StringReader(transitive ? "include Leaf.pug" : $"{directive} payload.txt"));
            sourceFactory
                .Setup(factory => factory(Document("Leaf.pug")))
                .Returns(() => new StringReader($"{directive} payload.txt"));
            sourceFactory
                .Setup(factory => factory(Document("payload.txt")))
                .Returns(() => new StringReader("Shared literal"));

            string[] expectedContent = ["Shared literal", "Shared literal"];
            foreach (string entry in new[] { "Entry.pug", "Other.pug" })
            {
                using StringReader reader = new("include Child.pug\ninclude Child.pug");
                ComposedTemplate result = TemplateComposer.Compose(Document(entry), reader, sourceFactory.Object, cache, new DiagnosticBag(), null, default);
                HashSet<TemplateReference> expectedDependencies =
                [
                    new TemplateReference(Document(entry)),
                    new TemplateReference(Document("Child.pug")),
                    new TemplateReference(Document("payload.txt"), isLiteral: true)
                ];
                if (transitive)
                    expectedDependencies.Add(new TemplateReference(Document("Leaf.pug")));

                Assert.Multiple
                (
                    () =>
                    {
                        Assert.That(result.IsValid, Is.True);
                        Assert.That
                        (
                            result.Tokens!.OfType<TextInterpolationToken>().Select(static token => ((LiteralExpressionSyntax) token.Expression.Syntax).Token.ValueText),
                            Is.EqualTo(expectedContent)
                        );
                        Assert.That(result.Dependencies, Is.EquivalentTo(expectedDependencies));
                    }
                );
            }

            sourceFactory.Verify(factory => factory(Document("Child.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(Document("Leaf.pug")), Times.Exactly(transitive ? 1 : 0));
            sourceFactory.Verify(factory => factory(Document("payload.txt")), Times.Once);
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldRetryFailedDependency(bool lexingFailure)
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .SetupSequence(factory => factory(Document("Shared.pug")))
                .Returns(() => lexingFailure ? new StringReader("p Partial\np(\n") : throw new IOException())
                .Returns(() => new StringReader("span Recovered"));

            Assert.That(ComposeResult("include Shared.pug", cache, sourceFactory.Object).IsValid, Is.False);
            ComposedTemplate recovered = Compose("include Shared.pug", cache, sourceFactory.Object);

            Assert.That(WriteTokens(recovered), Is.EqualTo("span Recovered"));
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Exactly(2));
        }

        // A lexically damaged include retains recoverable output but is not cacheable, so every occurrence is traversed and diagnosed.
        [Test]
        public static void Compose_ShouldReportEachTraversalOfRepeatedInvalidInclude()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("using System.Text\n?\np Kept"));

            ComposedTemplate result = ComposeResult("include Shared.pug\ninclude Shared.pug", cache, sourceFactory.Object);
            Assert.That(result.Tokens, Is.Not.Null);
            IReadOnlyList<Token> tokens = result.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(tokens.OfType<ErrorToken>().Count(), Is.EqualTo(2));
                    Assert.That(tokens.OfType<TagToken>().Count(), Is.EqualTo(2));
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(2));
                    Assert.That(result.Diagnostics.All(static diagnostic => diagnostic.Origin is DiagnosticOrigin.Lexer), Is.True);
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new SourceLocation?[] { new(2, 1), new(2, 1) }));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Exactly(2));
        }

        [Test]
        public static void Compose_ShouldKeepCachedLayoutOverridesIndependentAcrossEntries()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Layout.pug")))
                .Returns(() => new StringReader("article\n  block content\n    span Default"));

            ComposedTemplate
                first = Compose("extends Layout.pug\nblock content\n  p First", cache, sourceFactory.Object, "First.pug"),
                second = Compose("extends Layout.pug\nblock content\n  div Second", cache, sourceFactory.Object, "Second.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(WriteTokens(first), Is.EqualTo("article\n  p First"));
                    Assert.That(WriteTokens(second), Is.EqualTo("article\n  div Second"));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Layout.pug")), Times.Once);
        }

        // A successful entry warms tokenized layouts without treating their declarations as include fragments.
        [Test]
        public static void Compose_ShouldRetainRootLayoutDoctypeAcrossCachedEntries()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(Document("Layout.pug"))).Returns(() => new StringReader("\nusing System\ndoctype xml\nblock content\n  p Default"));

            ComposedTemplate
                first = Compose("extends Layout.pug\nblock content\n  p First", cache, sourceFactory.Object, "First.pug"),
                second = Compose("extends Layout.pug\nblock content\n  p Second", cache, sourceFactory.Object, "Second.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first.DeclaredDoctype, Is.Not.Null);
                    Assert.That(second.DeclaredDoctype, Is.SameAs(first.DeclaredDoctype));
                    Assert.That(second.DeclaredDoctype!.Value, Is.EqualTo("xml"));
                    Assert.That(second.DeclaredDoctype.SourceSpan.Document, Is.EqualTo(Document("Layout.pug")));
                    Assert.That(second.DeclaredDoctype.SourceSpan.Start, Is.EqualTo(new SourceLocation(3, 1)));
                    Assert.That(second.Tokens!.OfType<DoctypeToken>().Single(), Is.SameAs(second.DeclaredDoctype));
                    Assert.That(WriteTokens(second), Does.Contain("p Second"));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Layout.pug")), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // The declaring source can be the partial itself or its root layout. Warmed tokenization must
        // reject the declaration at the same insertion boundary and preserve its physical location.
        [Test]
        public static void Compose_ShouldRejectIncludedDeclaredDoctype([Values(false, true)] bool inherited, [Values(false, true)] bool warm)
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Partial.pug")))
                .Returns(() => new StringReader(inherited ? "extends Layout.pug" : "\ndoctype xml\np Partial"));
            if (inherited)
                sourceFactory.Setup(factory => factory(Document("Layout.pug"))).Returns(() => new StringReader("\ndoctype xml\np Layout"));
            if (warm)
                _ = Compose("extends Partial.pug", cache, sourceFactory.Object, "Warm.pug");

            ComposedTemplate result = ComposeResult("include Partial.pug", cache, sourceFactory.Object);
            SourceDocument declaringDocument = Document(inherited ? "Layout.pug" : "Partial.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Tokens, Is.Not.Null);
                    Assert.That(result.Tokens!.OfType<ErrorToken>().Count(), Is.EqualTo(1));
                    Assert.That(result.DeclaredDoctype, Is.Null);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo(Properties.Resources.TemplateTokenReader_UnexpectedIncludedDoctype));
                    Assert.That(result.Diagnostics[0].Code, Is.EqualTo("PUG023"));
                    Assert.That(result.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(declaringDocument));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document), Does.Contain(declaringDocument));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Partial.pug")), Times.Once);
            if (inherited)
                sourceFactory.Verify(factory => factory(Document("Layout.pug")), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Seed the fragment cache directly because normal include composition never publishes a
        // declaring document as a reusable fragment. The insertion boundary must still reject it.
        [Test]
        public static void Compose_ShouldRejectDeclaredDoctypeInCachedFragment()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            TemplateReference child = new(Document("Child.pug"));
            ComposedTemplate fragment = Compose("doctype xml\np Cached", new TemplateCompositionCache(), sourceFactory.Object, "Child.pug");
            Assert.That(fragment.DeclaredDoctype, Is.Not.Null);
            cache.StoreFragment(child, fragment);

            ComposedTemplate result = ComposeResult("include Child.pug", cache, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Tokens, Is.Not.Null);
                    Assert.That(result.Tokens!.OfType<ErrorToken>().Count(), Is.EqualTo(1));
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo(Properties.Resources.TemplateTokenReader_UnexpectedIncludedDoctype));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(child.Document));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(result.Dependencies, Does.Contain(child));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase("include Partial.txt")]
        [TestCase("include:plain Partial.pug")]
        public static void Compose_ShouldKeepDoctypeTextInLiteralInclude(string directive)
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Returns(() => new StringReader("doctype xml\nimg Body"));

            ComposedTemplate result = Compose(directive, cache, sourceFactory.Object);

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

        [Test]
        public static void Compose_ShouldRetainOverrideSourceDocumentsAcrossCachedLayoutEntries()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Layout.pug")))
                .Returns(() => new StringReader("article\n  block content\n    span Default"));

            ComposedTemplate
                first = Compose("extends Layout.pug\nblock content\n  p First", cache, sourceFactory.Object, "First.pug"),
                second = Compose("extends Layout.pug\nblock content\n  div Second", cache, sourceFactory.Object, "Second.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first.Tokens!.OfType<TagToken>().Last().SourceSpan.Document, Is.EqualTo(Document("First.pug")));
                    Assert.That(second.Tokens!.OfType<TagToken>().Last().SourceSpan.Document, Is.EqualTo(Document("Second.pug")));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Layout.pug")), Times.Once);
        }

        [Test]
        public static void Compose_ShouldPreserveIndentationWhenReusingFragmentAtDifferentDepths()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("div\n  span Shared"));

            ComposedTemplate
                first = Compose("main\n  include Shared.pug", cache, sourceFactory.Object),
                second = Compose("include Shared.pug", cache, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(WriteTokens(first), Is.EqualTo("main\n  div\n    span Shared"));
                    Assert.That(WriteTokens(second), Is.EqualTo("div\n  span Shared"));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        [Test]
        public static void Compose_ShouldPreserveSourceLocationsWhenReusingFragmentAtDifferentDepths()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("div\n  span Shared"));

            Compose("main\n  include Shared.pug", cache, sourceFactory.Object);
            ComposedTemplate result = Compose("include Shared.pug", cache, sourceFactory.Object);
            TagToken shared = result.Tokens!.OfType<TagToken>().Last();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(shared.SourceSpan.Document, Is.EqualTo(Document("Shared.pug")));
                    Assert.That(shared.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 3)));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        [Test]
        public static void Compose_ShouldPropagateCancellationDuringEntryReloadWithCachedDependencies()
        {
            TemplateCompositionCache cache = new();
            using CancellationTokenSource cancellation = new();

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Entry.pug")))
                .Callback(cancellation.Cancel)
                .Returns(() => new StringReader("include Shared.pug"));
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("span Shared"));

            Compose("include Shared.pug", cache, sourceFactory.Object);

            Assert.Throws<OperationCanceledException>
            (
                () => _ = TemplateComposer.Compose(Document("Entry.pug"), sourceFactory.Object, cache, new DiagnosticBag(), null, cancellation.Token)
            );

            sourceFactory.Verify(factory => factory(Document("Entry.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        // Seeding only the fragment cache isolates replay from source tokenization and keeps the snapshot entry-agnostic.
        [Test]
        public static void Compose_ShouldReplayCompleteStoredFragmentWithTransitiveDependencies()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            TemplateReference
                child = new(Document("Child.pug")),
                leaf = new(Document("Leaf.pug"));
            ComposedTemplate cachedTemplate = Compose("div\n  span Cached", new TemplateCompositionCache(), sourceFactory.Object, "Leaf.pug");
            cache.StoreFragment(child, new ComposedTemplate(cachedTemplate.Tokens!, cachedTemplate.Usings, [], [child, leaf]));
            using StringReader reader = new("main\n  include Child.pug\ninclude Child.pug");

            ComposedTemplate result = TemplateComposer.Compose(Document("Entry.pug"), reader, sourceFactory.Object, cache, new DiagnosticBag(), null, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(WriteTokens(result), Is.EqualTo("main\n  div\n    span Cached\ndiv\n  span Cached"));
                    Assert.That(result.Dependencies, Is.EquivalentTo(new[] { new TemplateReference(Document("Entry.pug")), child, leaf }));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldReplayCachedDiagnosticsPerOccurrence()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            TemplateReference child = new(Document("Child.pug"));
            ComposedTemplate template = Compose("span Cached", cache, sourceFactory.Object);
            Diagnostic warning = new("TEST001", "Warning", DiagnosticSeverity.Warning);
            cache.StoreFragment(child, new ComposedTemplate(template.Tokens!, template.Usings, [warning], [child]));

            ComposedTemplate result = ComposeResult("include Child.pug\ninclude Child.pug", cache, sourceFactory.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.True);
                    Assert.That(result.Diagnostics, Is.EqualTo(new[] { warning, warning }));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        // Replayed diagnostics belong to the cached fragment and must not contaminate a following sibling's cache entry.
        [Test]
        public static void Compose_ShouldScopeCachedDiagnosticToOwningFragment()
        {
            TemplateCompositionCache cache = new();
            TemplateReference
                first = new(Document("First.pug")),
                second = new(Document("Second.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Second.pug")))
                .Returns(() => new StringReader("p Second"));
            ComposedTemplate template = Compose("span Cached", cache, sourceFactory.Object);
            Diagnostic warning = new("TEST001", "First warning", DiagnosticSeverity.Warning);
            cache.StoreFragment(first, new ComposedTemplate(template.Tokens!, template.Usings, [warning], [first]));

            Diagnostic previous = new("TEST001", "Previous error", DiagnosticSeverity.Error);
            DiagnosticBag diagnostics = [previous];
            using StringReader reader = new("include First.pug\ninclude Second.pug");
            ComposedTemplate result = TemplateComposer.Compose(Document("Entry.pug"), reader, sourceFactory.Object, cache, diagnostics);
            Assert.That(cache.TryFindFragment(second, out ComposedTemplate? cached), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.True);
                    Assert.That(result.Diagnostics, Is.EqualTo(new[] { warning }));
                    Assert.That(diagnostics, Is.EqualTo(new[] { previous, warning }));
                    Assert.That(cached!.Diagnostics, Is.Empty);
                }
            );
            sourceFactory.Verify(factory => factory(Document("Second.pug")), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // The child is included under indentation, but its reusable entry must remain unindented and retain its inheritance subtree.
        [Test]
        public static void Compose_ShouldCacheNestedFragmentAsCompleteUnindentedSubtree()
        {
            TemplateCompositionCache cache = new();
            Dictionary<string, string> sources = new()
            {
                ["Child.pug"] = "extends Layout.pug\nblock content\n  include Leaf.pug",
                ["Layout.pug"] = "article\n  block content\n    p Default",
                ["Leaf.pug"] = "span Shared"
            };
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            foreach (KeyValuePair<string, string> source in sources)
                sourceFactory
                    .Setup(factory => factory(Document(source.Key)))
                    .Returns(() => new StringReader(source.Value));

            Compose("main\n  include Child.pug", cache, sourceFactory.Object);

            TemplateReference child = new(Document("Child.pug"));
            Assert.That(cache.TryFindFragment(child, out ComposedTemplate? cached), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(WriteTokens(cached!), Is.EqualTo("article\n  span Shared"));
                    Assert.That(cached!.Dependencies.Select(static dependency => dependency.Document!.Name), Is.EquivalentTo((string[]) ["Child.pug", "Layout.pug", "Leaf.pug"]));
                }
            );
            foreach (string name in sources.Keys)
                sourceFactory.Verify(factory => factory(Document(name)), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldIgnoreSameDocumentCachedFragmentForEntry()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Child.pug")))
                .Returns(() => new StringReader("p Cached"));
            Compose("include Child.pug", cache, sourceFactory.Object);
            Assert.That(cache.TryFindFragment(new TemplateReference(Document("Child.pug")), out _), Is.True);

            ComposedTemplate template = Compose("article Fresh", cache, sourceFactory.Object, "Child.pug");

            Assert.That(WriteTokens(template), Is.EqualTo("article Fresh"));
            sourceFactory.Verify(factory => factory(Document("Child.pug")), Times.Once);
        }

        [Test]
        public static void Compose_ShouldMergeDistinctImportsFromCachedFragments()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Child.pug")))
                .Returns(() => new StringReader("using System.Text\nusing System.IO\ninclude Leaf.pug"));
            sourceFactory
                .Setup(factory => factory(Document("Leaf.pug")))
                .Returns(() => new StringReader("using System.Text\nusing System.Collections.Generic\nspan Shared"));
            Compose("include Child.pug", cache, sourceFactory.Object);
            Assert.That(cache.TryFindFragment(new TemplateReference(Document("Child.pug")), out _), Is.True);

            ComposedTemplate template = Compose("using System.IO\ninclude Child.pug\ninclude Leaf.pug", cache, sourceFactory.Object);

            Assert.That
            (
                template.Usings.Select(static name => name.ToFullString()),
                Is.EquivalentTo((string[]) ["System.IO", "System.Text", "System.Collections.Generic"])
            );
            sourceFactory.Verify(factory => factory(Document("Child.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(Document("Leaf.pug")), Times.Once);
        }

        [TestCase("include Missing.pug", false)]
        [TestCase("extends Missing.pug", false)]
        [TestCase("include:raw Missing.pug", true)]
        public static void Compose_ShouldTrackEveryDependencyEncounteredByFailedNestedReference(string childSource, bool isLiteral)
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Child.pug")))
                .Returns(() => new StringReader(childSource));
            sourceFactory
                .Setup(factory => factory(Document("Missing.pug")))
                .Throws<IOException>();
            using StringReader reader = new("include Child.pug");

            ComposedTemplate result = TemplateComposer.Compose(Document("Entry.pug"), reader, sourceFactory.Object, cache, new DiagnosticBag(), null, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That
                    (
                        result.Dependencies,
                        Is.EquivalentTo
                        (
                            new[]
                            {
                                new TemplateReference(Document("Entry.pug")),
                                new TemplateReference(Document("Child.pug")),
                                new TemplateReference(Document("Missing.pug"), isLiteral)
                            }
                        )
                    );
                }
            );
        }

        // A parent failure must not publish the parent, but a child completed before the failure remains reusable during recovery.
        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_ShouldPreserveSuccessfulChildFragmentAfterParentFailure(bool lexingFailure)
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Parent.pug")))
                .Returns(() => new StringReader("include Good.pug\ninclude Missing.pug"));
            sourceFactory
                .Setup(factory => factory(Document("Good.pug")))
                .Returns(() => new StringReader("p Good"));
            sourceFactory
                .SetupSequence(factory => factory(Document("Missing.pug")))
                .Returns(() => lexingFailure ? new StringReader("?") : throw new IOException())
                .Returns(() => new StringReader("span Recovered"));

            ComposedTemplate failed = ComposeResult("include Parent.pug", cache, sourceFactory.Object);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(failed.IsValid, Is.False);
                    Assert.That(failed.Tokens, Is.Not.Null);
                    Assert.That(cache.TryFindFragment(new TemplateReference(Document("Parent.pug")), out _), Is.False);
                    Assert.That(cache.TryFindFragment(new TemplateReference(Document("Missing.pug")), out _), Is.False);
                    Assert.That(cache.TryFindFragment(new TemplateReference(Document("Good.pug")), out _), Is.True);
                }
            );

            ComposedTemplate recovered = Compose("include Parent.pug", cache, sourceFactory.Object);

            Assert.That(WriteTokens(recovered), Is.EqualTo("p Good\nspan Recovered"));
            sourceFactory.Verify(factory => factory(Document("Parent.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(Document("Good.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(Document("Missing.pug")), Times.Exactly(2));
        }

        [Test]
        public static void Compose_ShouldLeaveTraversedFragmentsUncachedAfterCancellation()
        {
            TemplateCompositionCache cache = new();
            using CancellationTokenSource cancellation = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Parent.pug")))
                .Returns(() => new StringReader("include Leaf.pug"));
            sourceFactory
                .SetupSequence(factory => factory(Document("Leaf.pug")))
                .Returns
                (
                    () =>
                    {
                        cancellation.Cancel();
                        return new StringReader("p Interrupted");
                    }
                )
                .Returns(() => new StringReader("p Recovered"));
            using StringReader reader = new("include Parent.pug");

            Assert.Throws<OperationCanceledException>
            (
                () => TemplateComposer.Compose(Document("Entry.pug"), reader, sourceFactory.Object, cache, new DiagnosticBag(), null, cancellation.Token)
            );
            Assert.That(cache.TryFindFragment(new TemplateReference(Document("Parent.pug")), out _), Is.False);
            Assert.That(cache.TryFindFragment(new TemplateReference(Document("Leaf.pug")), out _), Is.False);
        }

        // The entry is also literal content of the cached child; those roles must coexist without blocking fragment reuse.
        [TestCase("include:raw", "Entry.pug")]
        [TestCase("include", "Entry.txt")]
        public static void Compose_ShouldReuseCachedFragmentWithLiteralEntryDependency(string directive, string entryName)
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Child.pug")))
                .Returns(() => new StringReader($"{directive} {entryName}"));
            sourceFactory
                .Setup(factory => factory(Document(entryName)))
                .Returns(() => new StringReader("Literal entry content"));

            for (int index = 0; index < 2; index++)
            {
                using StringReader reader = new("include Child.pug\ninclude Child.pug");
                ComposedTemplate result = TemplateComposer.Compose(Document(entryName), reader, sourceFactory.Object, cache, new DiagnosticBag(), null, default);

                Assert.Multiple
                (
                    () =>
                    {
                        Assert.That(result.IsValid, Is.True);
                        Assert.That(result.Tokens!.OfType<TextInterpolationToken>().Count(), Is.EqualTo(2));
                        Assert.That
                        (
                            result.Dependencies,
                            Is.EquivalentTo
                            (
                                new[]
                                {
                                    new TemplateReference(Document(entryName)),
                                    new TemplateReference(Document(entryName), isLiteral: true),
                                    new TemplateReference(Document("Child.pug"))
                                }
                            )
                        );
                    }
                );
            }
            sourceFactory.Verify(factory => factory(Document(entryName)), Times.Once);
        }
    }
}
