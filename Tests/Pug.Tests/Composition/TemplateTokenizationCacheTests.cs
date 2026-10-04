/********************************************************************************
* TemplateTokenizationCacheTests.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    [TestFixture]
    internal sealed class TemplateTokenizationCacheTests
    {
        private TemplateTokenizationCache _cache = null!;

        [SetUp]
        public void Setup() => _cache = new();

        [Test]
        public void FindSource_BeforePublicationShouldReturnNull()
        {
            TemplateSource source = new(new SourceDocument("Page.pug", "Page.pug"));

            Assert.That(_cache.FindSource(source), Is.Null);
        }

        [Test]
        public void FindSource_EquivalentSourceShouldReturnPublishedInstance()
        {
            TemplateSource
                original = new(new SourceDocument("Logical.pug", Path.Combine("Templates", ".", "Page.pug"))),
                equivalent = new(new SourceDocument("Logical.pug", Path.GetFullPath(Path.Combine("Templates", "Page.pug"))));
            TokenizedTemplate template = new([], [], null);
            _cache.StoreSource(original, template);

            Assert.That(_cache.FindSource(equivalent), Is.SameAs(template));
        }

        [TestCase("Page.pug", "logical.pug")]
        [TestCase("Other.pug", "Logical.pug")]
        public void FindSource_DifferentPathOrDiagnosticNameShouldNotReuseTokens(string path, string name)
        {
            TemplateSource
                original = new(new SourceDocument("Logical.pug", "Page.pug")),
                other = new(new SourceDocument(name, path));
            TokenizedTemplate
                first = new([], [], null),
                second = new([], [], null);
            _cache.StoreSource(original, first);

            Assert.That(_cache.FindSource(other), Is.Null);
            _cache.StoreSource(other, second);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(_cache.FindSource(original), Is.SameAs(first));
                    Assert.That(_cache.FindSource(other), Is.SameAs(second));
                }
            );
        }

        [Test]
        public void StoreSource_RepeatedPublicationShouldKeepFirstInstance()
        {
            TemplateSource source = new(new SourceDocument("Page.pug", "Page.pug"));
            TokenizedTemplate
                first = new([], [], null),
                second = new([], [], null);

            _cache.StoreSource(source, first);
            _cache.StoreSource(source, second);

            Assert.That(_cache.FindSource(source), Is.SameAs(first));
        }
    }
}
