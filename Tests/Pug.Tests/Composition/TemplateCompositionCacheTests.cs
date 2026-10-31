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
