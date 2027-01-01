/********************************************************************************
* NodeTests.Element.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Linq;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class ElementNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateStaticElement()
        {
            ElementNode node = AssertParses<ElementNode>("section");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 8)));
                    Assert.That(node.Name.SourceSpan, Is.Null);
                    Assert.That(node.Name.ToFullString(), Is.EqualTo("\"section\""));
                    Assert.That(node.Attributes, Is.Empty);
                    Assert.That(node.IsSelfClosing, Is.False);
                    Assert.That(node.Body.Nodes, Is.Empty);
                }
            );
        }

        [Test]
        public static void Parse_ShouldPreserveShorthandModifierOrder()
        {
            ElementNode node = AssertParses<ElementNode>("p.card#content");
            ElementAttribute[] attributes = node.Attributes
                .Cast<ElementAttribute>()
                .ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(attributes.Select(attribute => attribute.Name), Is.EqualTo(new[] { "class", "id" }));
                    Assert.That(attributes.Select(attribute => attribute.Expression!.ToFullString()), Is.EqualTo(new[] { "\"card\"", "\"content\"" }));
                    Assert.That(attributes.Select(attribute => attribute.Source), Is.EqualTo(new[] { Source(1, 2, 7), Source(1, 7, 15) }));
                    Assert.That(attributes.Select(attribute => attribute.MustEscape), Has.All.False);
                }
            );
        }

        [TestCase("hidden", "hidden")]
        [TestCase("@click", "@click")]
        [TestCase("@Attributes", "@Attributes")]
        [TestCase("@attributes-extra", "@attributes-extra")]
        [TestCase("'@attributes'", "@attributes")]
        [TestCase("{...attrs}", "{...attrs}")]
        public static void Parse_ShouldPreserveValuelessElementAttribute(string input, string name)
        {
            ElementNode node = AssertParses<ElementNode>($"p({input})");

            Assert.That(node.Attributes, Has.Count.EqualTo(1));
            ElementAttribute attribute = (ElementAttribute) node.Attributes[0];
            Assert.That(attribute.Name, Is.EqualTo(name));
            Assert.That(attribute.Expression, Is.Null);
            Assert.That(attribute.MustEscape, Is.False);
        }

        [TestCase("section/")]
        [TestCase("section(hidden)/")]
        public static void Parse_ShouldParseSelfClosingElement(string input)
        {
            ElementNode node = AssertParses<ElementNode>(input);

            Assert.That(node.IsSelfClosing, Is.True);
            Assert.That(node.Body.Nodes, Is.Empty);
        }

        [TestCase("#first(id=\"second\")", nameof(AttributeToken), 8)]
        [TestCase("div#first#second", nameof(IdToken), 10)]
        [TestCase("div#a#b: if false: p Yes\nelse: p No", nameof(IdToken), 6)]
        [TestCase("div#first(id=\"second\")", nameof(AttributeToken), 11)]
        [TestCase("div(id=\"first\" id=\"second\")", nameof(AttributeToken), 16)]
        public static void Parse_ShouldRejectMultipleIds(string input, string tokenName, int column)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.That(diagnostics, Has.Length.EqualTo(1));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, tokenName)));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG014"));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
        }

        [TestCase("p(hidden).after", nameof(ClassToken), 10)]
        [TestCase("#box()#after", nameof(IdToken), 7)]
        [TestCase("div.foo(hidden)(title)", nameof(StartAttributesToken), 16)]
        [TestCase("p #[span().after]", nameof(ClassToken), 11)]
        [TestCase("p #[span(hidden)#after]", nameof(IdToken), 17)]
        [TestCase("p #[span()(hidden)]", nameof(StartAttributesToken), 11)]
        public static void Parse_ShouldRejectModifiersAfterAttributeList(string input, string tokenName, int column)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.That(diagnostics, Has.Length.EqualTo(1));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG014"));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, tokenName)));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, column)));
                }
            );
        }

        [Test]
        public static void Parse_ShouldPreserveAttributeItemOrder()
        {
            ElementNode node = AssertParses<ElementNode>("div.card#content(@attributes=base attr=@value @attributes!=overrides)");

            Assert.That(node.Attributes, Has.Count.EqualTo(5));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(((ElementAttribute) node.Attributes[0]).Name, Is.EqualTo("class"));
                    Assert.That(((ElementAttribute) node.Attributes[1]).Name, Is.EqualTo("id"));
                    Assert.That(((ElementAttributeSpread) node.Attributes[2]).Expression?.ToFullString(), Is.EqualTo("base"));
                    Assert.That(node.Attributes[2].MustEscape, Is.True);
                    Assert.That(((ElementAttribute) node.Attributes[3]).Name, Is.EqualTo("attr"));
                    Assert.That(node.Attributes[3].Expression?.ToFullString(), Is.EqualTo("@value"));
                    Assert.That(((ElementAttributeSpread) node.Attributes[4]).Expression?.ToFullString(), Is.EqualTo("overrides"));
                    Assert.That(node.Attributes[4].MustEscape, Is.False);
                }
            );
        }

        [TestCase("div(attr=@value)", "@value", true)]
        [TestCase("div(attr!=@value)", "@value", false)]
        [TestCase("div(attr=GetValue(@value))", "GetValue(@value)", true)]
        public static void Parse_ShouldKeepAtSignInsideAttributeExpression(string input, string expression, bool mustEscape)
        {
            ElementNode node = AssertParses<ElementNode>(input);

            Assert.That(node.Attributes, Has.Count.EqualTo(1));
            ElementAttribute attribute = (ElementAttribute) node.Attributes[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(attribute.Name, Is.EqualTo("attr"));
                    Assert.That(attribute.Expression!.ToFullString(), Is.EqualTo(expression));
                    Assert.That(attribute.MustEscape, Is.EqualTo(mustEscape));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRequireAttributeSpreadValue()
        {
            Diagnostic error = AssertParseDiagnostics("div(@attributes)")
                .Single();

            Assert.That(error.Code, Is.EqualTo("PUG007"));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 5)));
        }

        [Test]
        public static void Parse_ShouldAllowCommaBeforeAttributeSpread()
        {
            ElementNode node = AssertParses<ElementNode>("div(attr=(Type), @attributes=overrides)");

            Assert.That(node.Attributes, Has.Count.EqualTo(2));
            Assert.That(((ElementAttribute) node.Attributes[0]).Expression!.ToFullString(), Is.EqualTo("(Type)"));
            Assert.That(((ElementAttributeSpread) node.Attributes[1]).Expression?.ToFullString(), Is.EqualTo("overrides"));
        }

        [TestCase(".card", "class", "card")]
        [TestCase("#content", "id", "content")]
        public static void Parse_ShouldUseDivForShorthandElement(string input, string attributeName, string attributeValue)
        {
            ElementNode node = AssertParses<ElementNode>(input);
            ElementAttribute attribute = (ElementAttribute) node.Attributes[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Name.ToFullString(), Is.EqualTo("\"div\""));
                    Assert.That(node.Attributes, Has.Count.EqualTo(1));
                    Assert.That(attribute.Source, Is.EqualTo(Source(1, 1, input.Length + 1)));
                    Assert.That(attribute.Name, Is.EqualTo(attributeName));
                    Assert.That(attribute.Expression!.SourceSpan, Is.Null);
                    Assert.That(attribute.Expression!.ToFullString(), Is.EqualTo($"\"{attributeValue}\""));
                    Assert.That(attribute.MustEscape, Is.False);
                    Assert.That(node.IsSelfClosing, Is.False);
                    Assert.That(node.Body, Is.SameAs(Block.Empty));
                }
            );
        }

        [Test]
        public static void Parse_ShouldPreserveDynamicElementNameExpression()
        {
            ElementNode node = AssertParses<ElementNode>("#{componentTag}");

            Assert.That(node.Source, Is.EqualTo(Source(1, 1, 16)));
            Assert.That(node.Name.ToFullString(), Is.EqualTo("componentTag"));
        }

        [Test]
        public static void Parse_ShouldParseIndentedBody()
        {
            ElementNode
                node = AssertParses<ElementNode>("section\n  p Body"),
                child = AssertSingle<ElementNode>(node.Body);

            Assert.That(child.Name.ToFullString(), Is.EqualTo("\"p\""));
            Assert.That(AssertSingle<TextNode>(child.Body).Expression.ToFullString(), Is.EqualTo("\"Body\""));
        }

        [TestCase("p Inline")]
        [TestCase("p= value")]
        [TestCase("p/")]
        public static void Parse_ShouldRejectIndentedBodyAfterCompletedElement(string element)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(element + "\n  span");

            Assert.That(diagnostics, Has.Length.EqualTo(1));
            Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IndentToken))));
        }

        [Test]
        public static void Parse_ShouldRejectMeaningfulVoidElementContent([Values("area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr")] string name, [Values("", "doctype html\n", "doctype custom\n")] string preamble)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(preamble + name + "\n  span Body");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(1));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_VoidElementContent, name)));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG015"));
                    Assert.That(diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics[0].Document, Is.EqualTo(TestDocument));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(preamble.Length is 0 ? 1 : 2, 1)));
                }
            );
        }

        [TestCase("img Inline")]
        [TestCase("img= value")]
        [TestCase("img= 0")]
        [TestCase("img: span Body")]
        [TestCase("img.\n  #[span]")]
        [TestCase("img.\n  Body")]
        [TestCase("p #[img Inline]")]
        public static void Parse_ShouldRejectVoidContentAcrossBodyForms(string input)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "img")));
        }

        [Test]
        public static void Parse_ShouldAllowVoidElementContentInXmlMode()
        {
            Document document = ParseDocument("doctype xml\nimg\n  span");
            ElementNode element = (ElementNode) document.Body.Nodes[1];

            Assert.That(AssertSingle<ElementNode>(element.Body).Name.ToFullString(), Is.EqualTo("\"span\""));
        }

        [TestCase("#{name}\n  span", "name")]
        [TestCase("#{42}\n  span", "42")]
        [TestCase("#{\"input\"}\n  span", "\"input\"")]
        public static void Parse_ShouldDeferDynamicElementContentValidation(string input, string name)
        {
            ElementNode element = AssertParses<ElementNode>(input);

            Assert.That(element.Name.ToFullString(), Is.EqualTo(name));
            Assert.That(AssertSingle<ElementNode>(element.Body).Name.ToFullString(), Is.EqualTo("\"span\""));
        }

        [TestCase("img")]
        [TestCase("img/")]
        [TestCase("img.\n  ")]
        public static void Parse_ShouldAllowEmptyVoidElement(string input)
        {
            ElementNode element = AssertParses<ElementNode>(input);

            Assert.That(element.Name.ToFullString(), Is.EqualTo("\"img\""));
            Assert.That(element.Body.HasMeaningfulContent, Is.False);
        }

        [Test]
        public static void Parse_ShouldParseBlockExpansion()
        {
            ElementNode
                node = AssertParses<ElementNode>("section: p Body"),
                child = AssertSingle<ElementNode>(node.Body);

            Assert.That(child.Name.ToFullString(), Is.EqualTo("\"p\""));
            Assert.That(AssertSingle<TextNode>(child.Body).Expression.ToFullString(), Is.EqualTo("\"Body\""));
        }

        [Test]
        public static void Parse_ShouldParsePipelessBody()
        {
            ElementNode node = AssertParses<ElementNode>("script.\n  first line\n  second #{value}");

            Assert.That(node.Body.Nodes, Has.Count.EqualTo(2));
            Assert.That(node.Body.Nodes[0], Is.TypeOf<TextNode>());
            Assert.That(((TextNode) node.Body.Nodes[0]).Expression.ToFullString(), Is.EqualTo("\"  first line\\n  second \""));
            Assert.That(((TextNode) node.Body.Nodes[0]).MustEscape, Is.False);
            Assert.That(node.Body.Nodes[1], Is.TypeOf<TextNode>());
            Assert.That(((TextNode) node.Body.Nodes[1]).Expression.ToFullString(), Is.EqualTo("value"));
        }

        [Test]
        public static void Parse_ShouldKeepFollowingElementOutsideEmptyPipelessBody()
        {
            Document document = ParseDocument("script.\np Next");

            Assert.That(document.Body.Nodes, Has.Count.EqualTo(2));
            ElementNode
                script = (ElementNode) document.Body.Nodes[0],
                paragraph = (ElementNode) document.Body.Nodes[1];

            Assert.That(script.Body.Nodes, Is.Empty);
            Assert.That(paragraph.Name.ToFullString(), Is.EqualTo("\"p\""));
        }

        [Test]
        public static void Parse_ShouldParseInterpolatedElement()
        {
            ElementNode
                node = AssertParses<ElementNode>("p Before #[strong(data-kind=kind) important #{name}] after"),
                interpolation = (ElementNode) node.Body.Nodes[1];

            Assert.That(node.Body.Nodes, Has.Count.EqualTo(3));
            Assert.That(((TextNode) node.Body.Nodes[0]).Expression.ToFullString(), Is.EqualTo("\"Before \""));

            Assert.That(interpolation.Name.ToFullString(), Is.EqualTo("\"strong\""));
            Assert.That(interpolation.Attributes, Has.Count.EqualTo(1));
            Assert.That(interpolation.Body.Nodes, Has.Count.EqualTo(2));
            Assert.That(((TextNode) interpolation.Body.Nodes[0]).Expression.ToFullString(), Is.EqualTo("\"important \""));
            Assert.That(((TextNode) interpolation.Body.Nodes[1]).Expression.ToFullString(), Is.EqualTo("name"));

            Assert.That(((TextNode) node.Body.Nodes[2]).Expression.ToFullString(), Is.EqualTo("\" after\""));
        }

        [TestCase("p #[span/] tail")]
        [TestCase("p #[span.card(hidden)/] tail")]
        public static void Parse_ShouldResumeOuterTextAfterSelfClosingInterpolation(string input)
        {
            ElementNode node = AssertParses<ElementNode>(input);
            Assert.That(node.Body.Nodes, Has.Count.EqualTo(2));
            ElementNode span = (ElementNode) node.Body.Nodes[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(span.IsSelfClosing, Is.True);
                    Assert.That(span.Body.Nodes, Is.Empty);
                    Assert.That(((TextNode) node.Body.Nodes[1]).Expression.ToFullString(), Is.EqualTo("\" tail\""));
                }
            );
        }

        [TestCase("p Before #[strong: em Text] tail")]
        [TestCase("p.\n  Before #[strong: em Text] tail")]
        public static void Parse_ShouldParseNestedInterpolatedElement(string input)
        {
            ElementNode
                node = AssertParses<ElementNode>(input),
                strong = (ElementNode) node.Body.Nodes[1],
                emphasis = AssertSingle<ElementNode>(strong.Body);

            Assert.That(node.Body.Nodes, Has.Count.EqualTo(3));
            Assert.That(strong.Name.ToFullString(), Is.EqualTo("\"strong\""));
            Assert.That(emphasis.Name.ToFullString(), Is.EqualTo("\"em\""));
            Assert.That(AssertSingle<TextNode>(emphasis.Body).Expression.ToFullString(), Is.EqualTo("\"Text\""));
            Assert.That(((TextNode) node.Body.Nodes[2]).Expression.ToFullString(), Is.EqualTo("\" tail\""));
        }
    }
}
