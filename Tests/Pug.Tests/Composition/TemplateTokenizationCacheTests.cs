/********************************************************************************
* TemplateTokenizationCacheTests.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TemplateTokenizationCacheTests
    {
        private TemplateCompositionCache _cache = null!;

        [SetUp]
        public void Setup() => _cache = new();

        [Test]
        public void FindSource_BeforePublicationShouldReturnNull()
        {
            TemplateReference source = new(new SourceDocument("Page.pug", "Page.pug"));

            Assert.That(_cache.FindSource(source), Is.Null);
        }

        [Test]
        public void FindSource_EquivalentSourceShouldReusePublishedCollections()
        {
            TemplateReference
                original = new(new SourceDocument("Logical.pug", Path.Combine("Templates", ".", "Page.pug"))),
                equivalent = new(new SourceDocument("Logical.pug", Path.GetFullPath(Path.Combine("Templates", "Page.pug"))));
            TokenizedTemplate template = new(new List<Token>(), new List<NameSyntax>(), null);
            _cache.StoreSource(original, template);

            TokenizedTemplate cached = _cache.FindSource(equivalent)!.Value;
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(cached.Body, Is.SameAs(template.Body));
                    Assert.That(cached.Usings, Is.SameAs(template.Usings));
                }
            );
        }

        [TestCase("Page.pug", "logical.pug")]
        [TestCase("Other.pug", "Logical.pug")]
        public void FindSource_DifferentPathOrDiagnosticNameShouldNotReuseTokens(string path, string name)
        {
            TemplateReference
                original = new(new SourceDocument("Logical.pug", "Page.pug")),
                other = new(new SourceDocument(name, path));
            TokenizedTemplate
                first = new(new List<Token>(), new List<NameSyntax>(), null),
                second = new(new List<Token>(), new List<NameSyntax>(), null);
            _cache.StoreSource(original, first);

            Assert.That(_cache.FindSource(other), Is.Null);
            _cache.StoreSource(other, second);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(_cache.FindSource(original)!.Value.Body, Is.SameAs(first.Body));
                    Assert.That(_cache.FindSource(original)!.Value.Usings, Is.SameAs(first.Usings));
                    Assert.That(_cache.FindSource(other)!.Value.Body, Is.SameAs(second.Body));
                    Assert.That(_cache.FindSource(other)!.Value.Usings, Is.SameAs(second.Usings));
                }
            );
        }

        [Test]
        public void StoreSource_RepeatedPublicationShouldKeepFirstCollections()
        {
            TemplateReference source = new(new SourceDocument("Page.pug", "Page.pug"));
            TokenizedTemplate
                first = new(new List<Token>(), new List<NameSyntax>(), null),
                second = new(new List<Token>(), new List<NameSyntax>(), null);

            _cache.StoreSource(source, first);
            _cache.StoreSource(source, second);

            TokenizedTemplate cached = _cache.FindSource(source)!.Value;
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(cached.Body, Is.SameAs(first.Body));
                    Assert.That(cached.Usings, Is.SameAs(first.Usings));
                }
            );
        }
    }
}
