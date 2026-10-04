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
    using Exceptions;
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

        private static ComposedTemplate Compose(string source, TemplateTokenizationCache cache, Func<SourceDocument, TextReader> sourceFactory, string name = "Entry.pug")
        {
            using StringReader reader = new(source);
            return TemplateComposer.Compose
            (
                reader,
                cache,
                sourceFactory,
                Document(name),
                default
            );
        }

        private static string WriteTokens(ComposedTemplate template)
        {
            using StringWriter writer = new() { NewLine = "\n" };
            new TokenWriter(writer).Write(template.Tokens);
            return writer.ToString().TrimEnd('\n');
        }
        #endregion

        [Test]
        public static void Compose_RepeatedIncludeShouldReadPartialOnlyOnce()
        {
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("span Shared"));

            ComposedTemplate template = Compose
            (
                "include Shared.pug\ninclude Shared.pug",
                new TemplateTokenizationCache(),
                sourceFactory.Object
            );

            Assert.That(WriteTokens(template), Is.EqualTo("span Shared\nspan Shared"));
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        [Test]
        public static void Compose_SharedCacheShouldReadEntryAfreshWhileReusingItsDependency()
        {
            TemplateTokenizationCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .SetupSequence(factory => factory(Document("Entry.pug")))
                .Returns(() => new StringReader("p First\ninclude Shared.pug"))
                .Returns(() => new StringReader("article Second\ninclude Shared.pug"));
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("span Shared"));

            ComposedTemplate first = TemplateComposer.Compose
            (
                Document("Entry.pug"),
                cache,
                sourceFactory.Object,
                _ => { },
                default
            );
            ComposedTemplate second = TemplateComposer.Compose
            (
                Document("Entry.pug"),
                cache,
                sourceFactory.Object,
                _ => { },
                default
            );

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
        public static void Compose_SharedCacheShouldObserveTransitiveDependenciesInEveryComposition()
        {
            TemplateTokenizationCache cache = new();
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
                Mock<Action<SourceDocument>> sourceObserved = new(MockBehavior.Strict);
                MockSequence sequence = new();

                foreach (string name in expectedObservations)
                    sourceObserved.InSequence(sequence).Setup(observer => observer(Document(name)));

                ComposedTemplate template = TemplateComposer.Compose
                (
                    Document("Entry.pug"),
                    cache,
                    sourceFactory.Object,
                    sourceObserved.Object,
                    default
                );

                Assert.That(WriteTokens(template), Is.EqualTo("article\n  span Shared\narticle\n  span Shared"));

                foreach (string name in expectedObservations)
                    sourceObserved.Verify(observer => observer(Document(name)), Times.Once);
            }

            foreach (string name in expectedObservations)
                sourceFactory.Verify(factory => factory(Document(name)), Times.Exactly(name == "Entry.pug" ? 2 : 1));
        }

        [Test]
        public static void Compose_SharedCacheShouldReopenLiteralIncludesOncePerComposition()
        {
            TemplateTokenizationCache cache = new();
            string[] expectedLiterals = ["literal <content>", "literal <content>"];

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Child.pug")))
                .Returns(() => new StringReader("include:raw payload.txt"));
            sourceFactory
                .Setup(factory => factory(Document("payload.txt")))
                .Returns(() => new StringReader("literal <content>"));

            for (int iteration = 0; iteration < 2; iteration++)
            {
                ComposedTemplate template = Compose("include Child.pug\ninclude Child.pug", cache, sourceFactory.Object);

                Assert.That
                (
                    template.Tokens.OfType<TextInterpolationToken>().Select(static token => ((LiteralExpressionSyntax) token.Expression.Syntax).Token.ValueText),
                    Is.EqualTo(expectedLiterals)
                );
            }

            sourceFactory.Verify(factory => factory(Document("Child.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(Document("payload.txt")), Times.Exactly(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Compose_SharedCacheShouldRetryFailedDependencyWithoutPublishingPartialTokens(bool lexingFailure)
        {
            TemplateTokenizationCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .SetupSequence(factory => factory(Document("Shared.pug")))
                .Returns(() => lexingFailure ? new StringReader("p Partial\np(\n") : throw new IOException())
                .Returns(() => new StringReader("span Recovered"));

            Assert.Throws<SourceException>(() => Compose("include Shared.pug", cache, sourceFactory.Object));
            ComposedTemplate recovered = Compose("include Shared.pug", cache, sourceFactory.Object);

            Assert.That(WriteTokens(recovered), Is.EqualTo("span Recovered"));
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Exactly(2));
        }

        [Test]
        public static void Compose_SharedCachedLayoutShouldKeepEntryOverridesIndependent()
        {
            TemplateTokenizationCache cache = new();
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
                    Assert.That(first.Tokens.OfType<TagToken>().Last().SourceSpan.Document, Is.EqualTo(Document("First.pug")));
                    Assert.That(second.Tokens.OfType<TagToken>().Last().SourceSpan.Document, Is.EqualTo(Document("Second.pug")));
                }
            );
            sourceFactory.Verify(factory => factory(Document("Layout.pug")), Times.Once);
        }

        [Test]
        public static void Compose_SharedCachedIncludeShouldPreserveSourceLocationsAndIndependentIndentation()
        {
            TemplateTokenizationCache cache = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("div\n  span Shared"));

            ComposedTemplate
                first = Compose("main\n  include Shared.pug", cache, sourceFactory.Object),
                second = Compose("include Shared.pug", cache, sourceFactory.Object);
            TagToken shared = second.Tokens.OfType<TagToken>().Last();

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
        public static void Compose_SharedCacheShouldHonorCancellationWhileTraversingCachedDependency()
        {
            TemplateTokenizationCache cache = new();
            using CancellationTokenSource cancellation = new();

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Entry.pug")))
                .Returns(() => new StringReader("include Shared.pug"));
            sourceFactory
                .Setup(factory => factory(Document("Shared.pug")))
                .Returns(() => new StringReader("span Shared"));

            Mock<Action<SourceDocument>> sourceObserved = new(MockBehavior.Strict);
            sourceObserved
                .Setup(observer => observer(Document("Entry.pug")));
            sourceObserved
                .Setup(observer => observer(Document("Shared.pug")))
                .Callback(cancellation.Cancel);

            Compose("include Shared.pug", cache, sourceFactory.Object);

            Assert.Throws<OperationCanceledException>
            (
                () => TemplateComposer.Compose
                (
                    Document("Entry.pug"),
                    cache,
                    sourceFactory.Object,
                    sourceObserved.Object,
                    cancellation.Token
                )
            );

            sourceObserved.Verify(observer => observer(Document("Shared.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(Document("Shared.pug")), Times.Once);
        }

        [Test]
        public static void Compose_CachedFragmentShouldRejectCycleInDifferentReferenceContextAtSameDepth()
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

            SourceException exception = Assert.Throws<SourceException>
            (
                () => Compose
                (
                    "include X.pug\ninclude B.pug",
                    new TemplateTokenizationCache(),
                    sourceFactory.Object
                )
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Diagnostics[0].Message, Is.EqualTo("Circular template reference: B.pug -> A.pug -> D.pug -> B.pug"));
                    Assert.That(exception.Diagnostics[0].Document, Is.EqualTo(Document("D.pug")));
                    Assert.That(exception.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
