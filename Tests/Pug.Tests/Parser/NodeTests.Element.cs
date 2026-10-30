/********************************************************************************
* NodeTests.Element.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class ElementAttributeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldPreserveExpressionAttributeValue()
        {
            ExpressionSyntax expression = SyntaxFactory.ParseExpression("model.Title");
            AttributeToken token = new()
            {
                SourceSpan = new
                (
                    TestDocument,
                    new SourceLocation(2, 3),
                    new SourceLocation(2, 20)
                ),
                Expression = new(expression, null),
                HasFollowingItem = false,
                MustEscape = true,
                Name = "title"
            };

            ElementAttribute attribute = ElementAttribute.Parse(token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(attribute.Source, Is.EqualTo(Source(2, 3, 20)));
                    Assert.That(attribute.Name, Is.EqualTo("title"));
                    Assert.That(attribute.Expression!.Syntax, Is.SameAs(expression));
                    Assert.That(attribute.MustEscape, Is.True);
                }
            );
        }

        [Test]
        public static void Parse_ShouldPreserveValuelessAttribute()
        {
            AttributeToken token = new()
            {
                SourceSpan = new
                (
                    TestDocument,
                    new SourceLocation(2, 3),
                    new SourceLocation(2, 11)
                ),
                Expression = CSharpSyntax.Empty,
                HasFollowingItem = false,
                MustEscape = false,
                Name = "disabled"
            };

            ElementAttribute attribute = ElementAttribute.Parse(token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(attribute.Name, Is.EqualTo("disabled"));
                    Assert.That(attribute.Expression, Is.Null);
                }
            );
        }

        [TestCase(true, "class", "card")]
        [TestCase(false, "id", "content")]
        public static void Parse_ShouldCreateShorthandValueExpression(bool isClass, string name, string value)
        {
            ValueToken token = isClass
                ? new ClassToken
                {
                    SourceSpan = new
                    (
                        TestDocument,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, value.Length + 2)
                    ),
                    Value = value
                }
                : new IdToken
                {
                    SourceSpan = new
                    (
                        TestDocument,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, value.Length + 2)
                    ),
                    Value = value
                };

            ElementAttribute attribute = token switch
            {
                ClassToken @class => ElementAttribute.Parse(@class),
                IdToken id => ElementAttribute.Parse(id),
                _ => null!
            };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(attribute.Source, Is.EqualTo(Source(1, 1, value.Length + 2)));
                    Assert.That(attribute.Name, Is.EqualTo(name));
                    Assert.That(attribute.Expression!.ToFullString(), Is.EqualTo($"\"{value}\""));
                    Assert.That(attribute.MustEscape, Is.False);
                }
            );
        }
    }

    [TestFixture]
    internal sealed class ElementAttributeSpreadTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldPreserveExpressionAndSource()
        {
            ExpressionSyntax expression = SyntaxFactory.ParseExpression("additionalAttributes");
            AttributeSpreadToken token = new()
            {
                SourceSpan = new
                (
                    TestDocument,
                    new SourceLocation(3, 5),
                    new SourceLocation(3, 26)
                ),
                HasFollowingItem = false,
                Expression = new(expression, null),
                MustEscape = true
            };

            ElementAttributeSpread spread = ElementAttributeSpread.Parse(token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(spread.Source, Is.EqualTo(Source(3, 5, 26)));
                    Assert.That(spread.Expression.Syntax, Is.SameAs(expression));
                    Assert.That(spread.MustEscape, Is.True);
                }
            );
        }
    }

    [TestFixture]
    internal sealed class ElementNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCollectElementModifiers()
        {
            ElementNode node = AssertParses<ElementNode>
            (
                "section.card#content(title=model.Title hidden {...additional})/"
            );
            ElementAttribute
                classAttribute = (ElementAttribute) node.Attributes[0],
                idAttribute = (ElementAttribute) node.Attributes[1];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 8)));
                    Assert.That(node.Name.ToFullString(), Is.EqualTo("\"section\""));
                    Assert.That(node.Attributes, Has.Count.EqualTo(5));
                    Assert.That(node.IsSelfClosing, Is.True);
                    Assert.That(node.Body, Is.SameAs(Block.Empty));
                }
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(classAttribute.Source, Is.EqualTo(Source(1, 8, 13)));
                    Assert.That(classAttribute.Name, Is.EqualTo("class"));
                    Assert.That(classAttribute.Expression!.ToFullString(), Is.EqualTo("\"card\""));
                    Assert.That(classAttribute.MustEscape, Is.False);
                    Assert.That(idAttribute.Source, Is.EqualTo(Source(1, 13, 21)));
                    Assert.That(idAttribute.Name, Is.EqualTo("id"));
                    Assert.That(idAttribute.Expression!.ToFullString(), Is.EqualTo("\"content\""));
                    Assert.That(idAttribute.MustEscape, Is.False);
                    Assert.That(((ElementAttribute) node.Attributes[2]).Name, Is.EqualTo("title"));
                    Assert.That(((ElementAttribute) node.Attributes[2]).Expression!.ToFullString(), Is.EqualTo("model.Title"));
                    Assert.That(((ElementAttribute) node.Attributes[2]).MustEscape, Is.True);
                    Assert.That(((ElementAttribute) node.Attributes[3]).Name, Is.EqualTo("hidden"));
                    Assert.That(((ElementAttribute) node.Attributes[3]).Expression, Is.Null);
                    Assert.That(((ElementAttribute) node.Attributes[3]).MustEscape, Is.False);
                    Assert.That(((ElementAttributeSpread) node.Attributes[4]).Expression.ToFullString(), Is.EqualTo("additional"));
                    Assert.That(((ElementAttributeSpread) node.Attributes[4]).MustEscape, Is.True);
                }
            );
        }

        [TestCase("div#first#second", nameof(IdToken), 10)]
        [TestCase("div#first(id=\"second\")", nameof(AttributeToken), 11)]
        [TestCase("div(id=\"first\" id=\"second\")", nameof(AttributeToken), 16)]
        public static void Parse_ShouldRejectMultipleIds(string input, string tokenName, int column)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, tokenName)));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG015"));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
        }

        [Test]
        public static void Parse_ShouldPreserveAttributeItemOrder()
        {
            ElementNode node = AssertParses<ElementNode>("div({...base} attr=@value {!...overrides})");

            Assert.That(node.Attributes, Has.Count.EqualTo(3));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(((ElementAttributeSpread) node.Attributes[0]).Expression.ToFullString(), Is.EqualTo("base"));
                    Assert.That(((ElementAttributeSpread) node.Attributes[0]).MustEscape, Is.True);
                    Assert.That(((ElementAttribute) node.Attributes[1]).Name, Is.EqualTo("attr"));
                    Assert.That(((ElementAttribute) node.Attributes[1]).Expression!.ToFullString(), Is.EqualTo("@value"));
                    Assert.That(((ElementAttributeSpread) node.Attributes[2]).Expression.ToFullString(), Is.EqualTo("overrides"));
                    Assert.That(((ElementAttributeSpread) node.Attributes[2]).MustEscape, Is.False);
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
        public static void Parse_ShouldAllowCommaBeforeAttributeSpread()
        {
            ElementNode node = AssertParses<ElementNode>("div(attr=(Type), {...overrides})");

            Assert.That(node.Attributes, Has.Count.EqualTo(2));
            Assert.That(((ElementAttribute) node.Attributes[0]).Expression!.ToFullString(), Is.EqualTo("(Type)"));
            Assert.That(((ElementAttributeSpread) node.Attributes[1]).Expression.ToFullString(), Is.EqualTo("overrides"));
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
            ElementNode node = AssertParses<ElementNode>("#{componentTag}/");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 16)));
                    Assert.That(node.Name.ToFullString(), Is.EqualTo("componentTag"));
                    Assert.That(node.IsSelfClosing, Is.True);
                    Assert.That(node.Body, Is.SameAs(Block.Empty));
                }
            );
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
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG016"));
                    Assert.That(diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics[0].Document, Is.EqualTo(TestDocument));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(preamble.Length is 0 ? 1 : 2, 1)));
                }
            );
        }

        [TestCase("img Inline")]
        [TestCase("img= value")]
        [TestCase("img: span Body")]
        [TestCase("img.\n  Body")]
        [TestCase("p #[img Inline]")]
        public static void Parse_ShouldRejectVoidContentAcrossBodyForms(string input)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "img")));
        }

        [TestCase("doctype xml\nimg\n  span Body")]
        [TestCase("#{name}\n  span Body")]
        [TestCase("#{42}\n  span Body")]
        [TestCase("img")]
        [TestCase("img/")]
        [TestCase("img.\n  ")]
        public static void Parse_ShouldPermitElementContentAllowedByDocumentMode(string input)
        {
            Assert.DoesNotThrow(() => ParseDocument(input));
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

        [Test]
        public static void Parse_ShouldParseNestedInterpolatedElement()
        {
            ElementNode
                node = AssertParses<ElementNode>("p #[strong: em Text]"),
                strong = (ElementNode) node.Body.Nodes[0],
                emphasis = AssertSingle<ElementNode>(strong.Body);

            Assert.That(strong.Name.ToFullString(), Is.EqualTo("\"strong\""));
            Assert.That(emphasis.Name.ToFullString(), Is.EqualTo("\"em\""));
            Assert.That(AssertSingle<TextNode>(emphasis.Body).Expression.ToFullString(), Is.EqualTo("\"Text\""));
        }
    }
}
