/********************************************************************************
* TemplateCompositionCacheTests.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TemplateCompositionCacheTests
    {
        private static TemplateReference Reference(string name = "Shared", string filePath = "Shared.pug") => new
        (
            new SourceDocument(name, filePath)
        );

        private static TokenizedTemplate Tokenize(SourceDocument? document)
        {
            using SourceReader source = new
            (
                new StringReader("p Shared"),
                document
            );
            return TokenizedTemplate.Create
            (
                source,
                new DiagnosticBag(),
                null,
                default
            );
        }

        [Test]
        public static void TryFindSource_ShouldReturnNullForMissingSource()
        {
            TemplateCompositionCache cache = new();

            Assert.That(cache.TryFindSource(Reference(), out TokenizedTemplate? cached), Is.False);
            Assert.That(cached, Is.Null);
        }

        [Test]
        public static void TryFindFragment_ShouldReturnNullForMissingFragment()
        {
            TemplateCompositionCache cache = new();

            Assert.That(cache.TryFindFragment(Reference(), out ComposedTemplate? cached), Is.False);
            Assert.That(cached, Is.Null);
        }

        [TestCase("Shared.pug")]
        [TestCase("./Shared.pug")]
        public static void StoreSource_ShouldReuseSourceForEquivalentPaths(string filePath)
        {
            TemplateReference reference = Reference();
            TokenizedTemplate template = Tokenize(reference.Document);
            TemplateCompositionCache cache = new();

            cache.StoreSource(reference, template);

            Assert.That(cache.TryFindSource(Reference(filePath: filePath), out TokenizedTemplate? cached), Is.True);
            Assert.That(cached, Is.SameAs(template));
        }

        [TestCase("Shared.pug")]
        [TestCase("./Shared.pug")]
        public static void StoreFragment_ShouldReuseFragmentForEquivalentPaths(string filePath)
        {
            TemplateReference reference = Reference();
            ComposedTemplate fragment = new([], [], [], []);
            TemplateCompositionCache cache = new();

            cache.StoreFragment(reference, fragment);

            Assert.That(cache.TryFindFragment(Reference(filePath: filePath), out ComposedTemplate? cached), Is.True);
            Assert.That(cached, Is.SameAs(fragment));
        }

        [TestCase("Other", "Shared.pug")]
        [TestCase("shared", "Shared.pug")]
        [TestCase("Shared", "Other.pug")]
        public static void StoreSource_ShouldKeepDistinctDocumentsSeparate(string name, string filePath)
        {
            TemplateReference first = Reference(), second = Reference(name, filePath);
            TokenizedTemplate firstTemplate = Tokenize(first.Document), secondTemplate = Tokenize(second.Document);
            TemplateCompositionCache cache = new();

            cache.StoreSource(first, firstTemplate);
            cache.StoreSource(second, secondTemplate);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(cache.TryFindSource(first, out TokenizedTemplate? cachedFirst), Is.True);
                    Assert.That(cachedFirst, Is.SameAs(firstTemplate));
                    Assert.That(cache.TryFindSource(second, out TokenizedTemplate? cachedSecond), Is.True);
                    Assert.That(cachedSecond, Is.SameAs(secondTemplate));
                }
            );
        }

        [TestCase("Other", "Shared.pug")]
        [TestCase("shared", "Shared.pug")]
        [TestCase("Shared", "Other.pug")]
        public static void StoreFragment_ShouldKeepDistinctDocumentsSeparate(string name, string filePath)
        {
            TemplateReference first = Reference(), second = Reference(name, filePath);
            ComposedTemplate firstFragment = new([], [], [], []), secondFragment = new([], [], [], []);
            TemplateCompositionCache cache = new();

            cache.StoreFragment(first, firstFragment);
            cache.StoreFragment(second, secondFragment);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(cache.TryFindFragment(first, out ComposedTemplate? cachedFirst), Is.True);
                    Assert.That(cachedFirst, Is.SameAs(firstFragment));
                    Assert.That(cache.TryFindFragment(second, out ComposedTemplate? cachedSecond), Is.True);
                    Assert.That(cachedSecond, Is.SameAs(secondFragment));
                }
            );
        }

        [Test]
        public static void StoreSource_ShouldRetainFirstStoredSource()
        {
            TemplateReference reference = Reference();
            TokenizedTemplate first = Tokenize(reference.Document), second = Tokenize(reference.Document);
            TemplateCompositionCache cache = new();

            cache.StoreSource(reference, first);
            cache.StoreSource(reference, second);

            Assert.That(cache.TryFindSource(reference, out TokenizedTemplate? cached), Is.True);
            Assert.That(cached, Is.SameAs(first));
        }

        [Test]
        public static void StoreFragment_ShouldRetainFirstStoredFragment()
        {
            TemplateReference reference = Reference();
            ComposedTemplate first = new([], [], [], []), second = new([], [], [], []);
            TemplateCompositionCache cache = new();

            cache.StoreFragment(reference, first);
            cache.StoreFragment(reference, second);

            Assert.That(cache.TryFindFragment(reference, out ComposedTemplate? cached), Is.True);
            Assert.That(cached, Is.SameAs(first));
        }

        [TestCase(false, null)]
        [TestCase(true, null)]
        [TestCase(true, "")]
        public static void StoreSource_ShouldLeavePathlessSourcesUncached(bool hasDocument, string? filePath)
        {
            SourceDocument? document = hasDocument ? new("Inline", filePath) : null;
            TemplateReference reference = new(document);
            TemplateCompositionCache cache = new();
            using SourceReader source = new
            (
                new StringReader("p Inline"),
                document
            );
            TokenizedTemplate template = TokenizedTemplate.Create
            (
                source,
                new DiagnosticBag(),
                null,
                default
            );

            cache.StoreSource(reference, template);

            Assert.That(cache.TryFindSource(reference, out TokenizedTemplate? cached), Is.False);
            Assert.That(cached, Is.Null);
        }

        [TestCase(false, null)]
        [TestCase(true, null)]
        [TestCase(true, "")]
        public static void StoreFragment_ShouldLeavePathlessFragmentsUncached(bool hasDocument, string? filePath)
        {
            SourceDocument? document = hasDocument ? new("Inline", filePath) : null;
            TemplateReference reference = new(document);
            TemplateCompositionCache cache = new();
            ComposedTemplate fragment = new([], [], [], []);

            cache.StoreFragment(reference, fragment);

            Assert.That(cache.TryFindFragment(reference, out ComposedTemplate? cached), Is.False);
            Assert.That(cached, Is.Null);
        }
    }
}
