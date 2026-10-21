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
            return TemplateComposer.Compose(Document(name), reader, sourceFactory, cache);
        }

        private static string WriteTokens(ComposedTemplate template)
        {
            using StringWriter writer = new() { NewLine = "\n" };
            new TokenWriter(writer).Write(template.Tokens!);
            return writer.ToString().TrimEnd('\n');
        }
        #endregion

        [TestCase("include Shared.pug\ninclude Shared.pug")]
        [TestCase("include Shared\ninclude Shared.pug")]
        public static void Compose_ShouldReadRepeatedIncludeOnce(string source)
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

        [Test]
        public static void Compose_ShouldReloadEntryAndReuseDependencies()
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
                first = TemplateComposer.Compose(Document("Entry.pug"), sourceFactory.Object, cache, null, default),
                second = TemplateComposer.Compose(Document("Entry.pug"), sourceFactory.Object, cache, null, default);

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
        public static void Compose_ShouldTrackCachedTransitiveDependencies()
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
                ComposedTemplate result = TemplateComposer.Compose(Document("Entry.pug"), sourceFactory.Object, cache, null, default);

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
        public static void Compose_ShouldReuseLiteralIncludesAcrossEntries(bool transitive, string directive)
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
                ComposedTemplate result = TemplateComposer.Compose(Document(entry), reader, sourceFactory.Object, cache, null, default);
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
        public static void Compose_ShouldRetryFailedDependencies(bool lexingFailure)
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

        [Test]
        public static void Compose_RepeatedRecoveryShouldReportEachTraversal()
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
                    Assert.That(result.Diagnostics.All(static diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Lexer), Is.True);
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new SourceLocation?[] { new(2, 1), new(2, 1) }));
                    Assert.That(result.Usings.Select(static name => name.ToString()), Is.EqualTo(new[] { "System.Text" }));
                    Assert.That(result.Dependencies.Select(static dependency => dependency.Document!.Name), Is.EquivalentTo(new[] { "Entry.pug", "Shared.pug" }));
                    Assert.That(cache.TryFindSource(new TemplateReference(Document("Shared.pug")), out _), Is.False);
                    Assert.That(cache.TryFindFragment(new TemplateReference(Document("Shared.pug")), out _), Is.False);
                }
            );
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Exactly(2));
        }

        [Test]
        public static void Compose_ShouldKeepCachedLayoutOverridesIndependent()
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
                    Assert.That(first.Tokens!.OfType<TagToken>().Last().SourceSpan.Document, Is.EqualTo(Document("First.pug")));
                    Assert.That(second.Tokens!.OfType<TagToken>().Last().SourceSpan.Document, Is.EqualTo(Document("Second.pug")));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Layout.pug")), Times.Once);
        }

        [Test]
        public static void Compose_ShouldPreserveCachedLocationsAndIndentation()
        {
            TemplateCompositionCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("div\n  span Shared"));

            ComposedTemplate
                first = Compose("main\n  include Shared.pug", cache, sourceFactory.Object),
                second = Compose("include Shared.pug", cache, sourceFactory.Object);
            TagToken shared = second.Tokens!.OfType<TagToken>().Last();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(WriteTokens(first), Is.EqualTo("main\n  div\n    span Shared"));
                    Assert.That(WriteTokens(second), Is.EqualTo("div\n  span Shared"));
                    Assert.That(shared.SourceSpan.Document, Is.EqualTo(Document("Shared.pug")));
                    Assert.That(shared.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 3)));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        [Test]
        public static void Compose_ShouldHonorCancellationWithCachedDependencies()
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
                () => _ = TemplateComposer.Compose(Document("Entry.pug"), sourceFactory.Object, cache, null, cancellation.Token)
            );

            sourceFactory.Verify(factory => factory(Document("Entry.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        [Test]
        public static void Compose_ShouldDetectCachedCyclesAcrossReferenceContexts()
        {
            Dictionary<string, string> sources = new()
            {
                ["X.pug"] = "include Y.pug",
                ["Y.pug"] = "include D.pug",
                ["A.pug"] = "block content\n  p Default",
                ["B.pug"] = "extends A.pug\nblock content\n  include D.pug",
                ["D.pug"] = "extends B.pug\nblock content\n  p Safe"
            };
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            foreach (KeyValuePair<string, string> source in sources)
                sourceFactory
                    .Setup(factory => factory(Document(source.Key)))
                    .Returns(() => new StringReader(source.Value));

            ComposedTemplate result = ComposeResult
            (
                "include X.pug\ninclude B.pug",
                new TemplateCompositionCache(),
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo("Circular template reference: B.pug -> A.pug -> D.pug -> B.pug"));
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(Document("D.pug")));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void Compose_ShouldReuseFragmentsWithTransitiveDependencies()
        {
            TemplateCompositionCache cache = new();
            TemplateReference
                child = new(Document("Child.pug")),
                leaf = new(Document("Leaf.pug"));
            ComposedTemplate cachedTemplate = Compose("div\n  span Cached", new TemplateCompositionCache(), _ => throw new AssertionException("Unexpected source read"), "Leaf.pug");
            cache.StoreFragment(child, new ComposedTemplate(cachedTemplate.Tokens!, cachedTemplate.Usings, [], [child, leaf]));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            using StringReader reader = new("main\n  include Child.pug\ninclude Child.pug");

            ComposedTemplate result = TemplateComposer.Compose(Document("Entry.pug"), reader, sourceFactory.Object, cache, null, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(WriteTokens(result), Is.EqualTo("main\n  div\n    span Cached\ndiv\n  span Cached"));
                    Assert.That(result.Dependencies, Is.EquivalentTo(new[] { new TemplateReference(Document("Entry.pug")), child, leaf }));
                    Assert.That(cache.TryFindSource(child, out _), Is.False);
                    Assert.That(WriteTokens(cachedTemplate), Is.EqualTo("div\n  span Cached"));
                    Assert.That(result.Tokens!.OfType<EosToken>().Single().SourceSpan.Document, Is.EqualTo(Document("Entry.pug")));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void Compose_ShouldReplayCachedDiagnosticsPerInclude()
        {
            TemplateCompositionCache cache = new();
            TemplateReference child = new(Document("Child.pug"));
            ComposedTemplate template = Compose("span Cached", cache, _ => throw new AssertionException("Unexpected source read"));
            SourceDiagnostic warning = new("Warning", SourceDiagnosticSeverity.Warning);
            cache.StoreFragment(child, new ComposedTemplate(template.Tokens!, template.Usings, [warning], [child]));

            ComposedTemplate result = ComposeResult("include Child.pug\ninclude Child.pug", cache, _ => throw new AssertionException("Unexpected source read"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.True);
                    Assert.That(result.Diagnostics, Is.EqualTo(new[] { warning, warning }));
                }
            );
        }

        [Test]
        public static void Compose_ShouldScopeCachedDiagnosticsToSubtree()
        {
            TemplateCompositionCache cache = new();
            TemplateReference
                first = new(Document("First.pug")),
                second = new(Document("Second.pug"));
            ComposedTemplate template = Compose("span Cached", cache, _ => throw new AssertionException("Unexpected source read"));
            SourceDiagnostic warning = new("First warning", SourceDiagnosticSeverity.Warning);
            cache.StoreFragment(first, new ComposedTemplate(template.Tokens!, template.Usings, [warning], [first]));

            ComposedTemplate result = ComposeResult("include First.pug\ninclude Second.pug", cache, _ => new StringReader("p Second"));
            Assert.That(cache.TryFindFragment(second, out ComposedTemplate? cached), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.True);
                    Assert.That(result.Diagnostics, Is.EqualTo(new[] { warning }));
                    Assert.That(cached!.Diagnostics, Is.Empty);
                }
            );
        }

        [Test]
        public static void Compose_ShouldCacheCompleteUnindentedFragments()
        {
            TemplateCompositionCache cache = new();
            Dictionary<string, string> sources = new()
            {
                ["Child.pug"] = "extends Layout.pug\nblock content\n  include Leaf.pug",
                ["Layout.pug"] = "article\n  block content\n    p Default",
                ["Leaf.pug"] = "span Shared"
            };

            Compose("main\n  include Child.pug", cache, document => new StringReader(sources[document.Name!]));

            TemplateReference child = new(Document("Child.pug"));
            Assert.That(cache.TryFindFragment(child, out ComposedTemplate? cached), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(WriteTokens(cached!), Is.EqualTo("article\n  span Shared"));
                    Assert.That(cached!.Dependencies.Select(static dependency => dependency.Document!.Name), Is.EquivalentTo((string[]) ["Child.pug", "Layout.pug", "Leaf.pug"]));
                    Assert.That(cache.TryFindFragment(new TemplateReference(Document("Entry.pug")), out _), Is.False);
                }
            );
        }

        [Test]
        public static void Compose_ShouldIgnoreCachedEntryFragments()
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
        public static void Compose_ShouldMergeDistinctCachedImports()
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
        public static void Compose_FailedIncludeShouldTrackMissingDependencies(string childSource, bool isLiteral)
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

            ComposedTemplate result = TemplateComposer.Compose(Document("Entry.pug"), reader, sourceFactory.Object, cache, null, default);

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
                    Assert.That(cache.TryFindFragment(new TemplateReference(Document("Child.pug")), out _), Is.False);
                    Assert.That(cache.TryFindFragment(new TemplateReference(Document("Missing.pug"), isLiteral), out _), Is.False);
                    Assert.That(result.Diagnostics[0].Document, Is.EqualTo(Document("Child.pug")));
                    Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, isLiteral ? 13 : 1)));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_FailedParentShouldPreserveCachedChild(bool lexingFailure)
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
                    Assert.That(failed.Tokens is not null, Is.EqualTo(lexingFailure));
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
        public static void Compose_ShouldLeaveCanceledFragmentsUncached()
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
                () => TemplateComposer.Compose(Document("Entry.pug"), reader, sourceFactory.Object, cache, null, cancellation.Token)
            );
            Assert.That(cache.TryFindFragment(new TemplateReference(Document("Parent.pug")), out _), Is.False);
            Assert.That(cache.TryFindFragment(new TemplateReference(Document("Leaf.pug")), out _), Is.False);
        }

        [TestCase("include:raw", "Entry.pug")]
        [TestCase("include", "Entry.txt")]
        public static void Compose_ShouldReuseFragmentsWithEntryLiteralIncludes(string directive, string entryName)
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
                ComposedTemplate result = TemplateComposer.Compose(Document(entryName), reader, sourceFactory.Object, cache, null, default);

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
