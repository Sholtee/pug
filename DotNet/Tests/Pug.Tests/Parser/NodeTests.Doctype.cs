/********************************************************************************
* NodeTests.Doctype.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Composition;
    using Lexer;

    [TestFixture]
    internal sealed class DocTypeTests
    {
        public static IEnumerable<TestCaseData> WellKnownTypes
        {
            get
            {
                yield return Create("", DocType.Html);
                yield return Create("HTML", DocType.Html);
                yield return Create("xml", DocType.Xml);
                yield return Create("transitional", DocType.Transitional);
                yield return Create("strict", DocType.Strict);
                yield return Create("frameset", DocType.Frameset);
                yield return Create("1.1", DocType.Xhtml11);
                yield return Create("basic", DocType.Basic);
                yield return Create("mobile", DocType.Mobile);
                yield return Create("plist", DocType.Plist);

                static TestCaseData Create(string value, DocType expected) => new TestCaseData(value, expected)
                    .SetName($"{nameof(Parse_ShouldReturnWellKnownType)}({(value.Length is 0 ? "default" : value)})");
            }
        }

        public static IEnumerable<TestCaseData> InferenceCases()
        {
            ElementNode html = Element("html");
            MixinDeclarationNode
                header = new(default, "header", null, Block.Empty),
                page = new
                (
                    default,
                    "page",
                    null,
                    new Block(html)
                );

            yield return Create("empty body", null);
            yield return Create("static html", DocType.Html, html);
            yield return Create("leading mixins", DocType.Html, header, page, html);
            yield return Create("html only inside a mixin", null, page);
            yield return Create("non-html element before html", null, Element("div"), html);
            yield return Create("silent comment before html", DocType.Html, new CommentNode(default, "hidden", false), html);
            yield return Create("rendered comment before html", null, new CommentNode(default, "visible", true), html);

            // The literal in #{"html"} has a source span, unlike a static tag name.
            ElementNode dynamicHtml = html with
            {
                Name = html.Name with { SourceSpan = new SourceSpan() }
            };
            yield return Create("dynamic html", null, dynamicHtml);

            static ElementNode Element(string name) => new
            (
                default,
                CSharpSyntax.FromStringLiteral(name),
                [],
                false,
                Block.Empty
            );

            static TestCaseData Create(string scenario, DocType? expected, params Node[] nodes) => new TestCaseData
            (
                new Block(nodes),
                expected
            )
            .SetName($"{nameof(Infer_ShouldUseFirstContentNode)}({scenario})");
        }

        [TestCaseSource(nameof(InferenceCases))]
        public static void Infer_ShouldUseFirstContentNode(Block body, DocType? expected)
        {
            DocType? actual = DocType.Infer(body);

            Assert.That(actual, Is.SameAs(expected));
        }

        [TestCaseSource(nameof(WellKnownTypes))]
        public static void Parse_ShouldReturnWellKnownType(string value, DocType expected)
        {
            DocType actual = DocType.Parse(value);

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public static void Parse_ShouldCreateNonTerseModeTypeForCustomValue()
        {
            DocType actual = DocType.Parse("html PUBLIC custom");

            Assert.Multiple(() =>
            {
                Assert.That(actual.Name, Is.EqualTo("html PUBLIC custom"));
                Assert.That(actual.PublicId, Is.Null);
                Assert.That(actual.SystemId, Is.Null);
                Assert.That(actual.Mode, Is.EqualTo(DocumentMode.NonTerse));
            });
        }
    }

    [TestFixture]
    internal sealed class DoctypeNodeTests : NodeTest
    {
        private static IEnumerable<TestCaseData> UnexpectedDoctypes()
        {
            DoctypeToken token = new()
            {
                SourceSpan = Source(1, 1, 13),
                Value = "html"
            };
            EosToken end = new()
            {
                SourceSpan = Source(1, 13, 13)
            };

            yield return Create("undeclared", null, [token, end]);
            yield return Create("equal but distinct", token, [token with { }, end]);

            static TestCaseData Create(string scenario, DoctypeToken? declared, Token[] tokens)
            {
                ComposedTemplate template = new(tokens, [], [], [], declared);
                return new TestCaseData(template)
                    .SetName($"{nameof(Parse_ShouldRejectUnexpectedDoctype)}({scenario})");
            }
        }

        [TestCase("doctype html", "html", DocumentMode.Html)]
        [TestCase("doctype", "html", DocumentMode.Html)]
        [TestCase("doctype xml", "xml", DocumentMode.Xml)]
        [TestCase("doctype custom", "custom", DocumentMode.NonTerse)]
        public static void Parse_ShouldCreateDoctype(string input, string name, DocumentMode mode)
        {
            Document document = ParseDocument(input);
            DoctypeNode node = AssertSingle<DoctypeNode>(document.Body);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, input.Length + 1)));
                    Assert.That(node.Type.Name, Is.EqualTo(name));
                    Assert.That(node.Type.Mode, Is.EqualTo(mode));
                    Assert.That(document.DocType, Is.SameAs(node.Type));
                }
            );
        }

        [TestCaseSource(nameof(UnexpectedDoctypes))]
        public static void Parse_ShouldRejectUnexpectedDoctype(ComposedTemplate template)
        {
            DiagnosticBag diagnostics = new();

            Assert.That(Parser.TryParse(template, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);
            Assert.That(diagnostics.Single().Code, Is.EqualTo("PUG014"));
        }
    }
}

