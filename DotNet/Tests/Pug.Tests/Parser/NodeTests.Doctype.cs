/********************************************************************************
* NodeTests.Doctype.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using Moq;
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

    [TestFixture]
    internal sealed class DocumentTests : NodeTest
    {
        [TestCase("", ".html")]
        [TestCase("doctype", ".html")]
        [TestCase("doctype html\nsvg", ".html")]
        [TestCase("doctype html\nplist", ".html")]
        [TestCase("html: svg", ".html")]
        [TestCase("doctype custom\nsvg", ".html")]
        [TestCase("doctype strict", ".xhtml")]
        [TestCase("doctype transitional", ".xhtml")]
        [TestCase("doctype frameset", ".xhtml")]
        [TestCase("doctype 1.1", ".xhtml")]
        [TestCase("doctype basic", ".xhtml")]
        [TestCase("doctype mobile", ".xhtml")]
        [TestCase("doctype plist", ".plist")]
        [TestCase("doctype plist\nsvg", ".plist")]
        [TestCase("doctype svg", ".svg")]
        [TestCase("doctype SVG", ".svg")]
        [TestCase("doctype svg\np", ".svg")]
        [TestCase("doctype svg\nplist", ".svg")]
        [TestCase("plist: dict", ".plist")]
        [TestCase("doctype xml\nplist", ".plist")]
        [TestCase("| #[plist: dict]", ".plist")]
        [TestCase("doctype xml\n//- hidden\n|  #[plist] ", ".plist")]
        [TestCase("plist\n| #[plist]", ".html")]
        [TestCase("| #[svg]#[plist]", ".html")]
        [TestCase("svg: circle", ".svg")]
        [TestCase("| #[svg: circle]", ".svg")]
        [TestCase("doctype xml\n| #[svg]", ".svg")]
        [TestCase("|\nsvg\n|", ".svg")]
        [TestCase("|  #[svg] ", ".svg")]
        [TestCase("| text#[svg]", ".html")]
        [TestCase("| #[svg]text", ".html")]
        [TestCase("svg\n| #[svg]", ".html")]
        [TestCase("doctype xml\n| #[svg]#[svg]", ".xml")]
        [TestCase("- var size = 16\nsvg(width=size)", ".svg")]
        [TestCase("svg\n//- hidden", ".svg")]
        [TestCase("doctype xml\nsvg: svg", ".svg")]
        [TestCase("doctype xml\nsvg\n- _ = 1", ".svg")]
        [TestCase("doctype xml\n//- hidden\nmixin icon: path\nsvg", ".svg")]
        [TestCase("doctype xml", ".xml")]
        [TestCase("doctype xml\nfeed", ".xml")]
        [TestCase("doctype xml\nSVG", ".xml")]
        [TestCase("doctype xml\nPLIST", ".xml")]
        [TestCase("doctype xml\nplist\nsvg", ".xml")]
        [TestCase("doctype xml\nsvg\nsvg", ".xml")]
        [TestCase("mixin icon: svg", ".html")]
        [TestCase("div: svg", ".html")]
        [TestCase("#{\"svg\"}", ".html")]
        [TestCase("#{\"plist\"}", ".html")]
        [TestCase("// visible\nsvg", ".html")]
        [TestCase("svg\n// visible", ".html")]
        [TestCase("svg\n= 1", ".html")]
        [TestCase("svg\np", ".html")]
        public static void OutputExtension_ShouldMatchDoctypeAndRoot(string input, string expected)
        {
            Document document = ParseDocument(input);

            Assert.That(document.OutputExtension, Is.EqualTo(expected));
        }

        [Test]
        public static void OutputExtension_ShouldInspectTheBodyOnlyOnFirstRead()
        {
            IReadOnlyList<Node> content = ParseDocument("svg").Body.Nodes;
            Mock<IReadOnlyList<Node>> nodes = new(MockBehavior.Strict);
            nodes
                .Setup(list => list.GetEnumerator())
                .Returns(content.GetEnumerator);

            Block body = new(nodes.Object);
            nodes.Invocations.Clear();

            Document document = new([], body, null);
            nodes.VerifyNoOtherCalls();

            string first = document.OutputExtension;
            Assert.That(first, Is.EqualTo(".svg"));
            Assert.That(document.OutputExtension, Is.EqualTo(first));
            nodes.Verify(list => list.GetEnumerator(), Times.Once);
        }
    }
}

