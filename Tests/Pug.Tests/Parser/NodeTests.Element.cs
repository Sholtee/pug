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
    using Internals;

    [TestFixture]
    internal sealed class ElementAttributeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateExpressionAttribute()
        {
            ExpressionSyntax expression = SyntaxFactory.ParseExpression("model.Title");
            AttributeToken token = new()
            {
                Document = TestDocument,
                Start = new SourceLocation(2, 3),
                End = new SourceLocation(2, 20),
                Expression = expression,
                HasTrailingSeparator = false,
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
                    Assert.That(attribute.Value, Is.TypeOf<ExpressionAttributeValue>());
                    Assert.That(((ExpressionAttributeValue) attribute.Value).Expression, Is.SameAs(expression));
                    Assert.That(attribute.MustEscape, Is.True);
                }
            );
        }

        [TestCase(true, "class", "card")]
        [TestCase(false, "id", "content")]
        public static void Parse_ShouldCreateStaticShorthand(bool isClass, string name, string value)
        {
            ValueToken token = isClass
                ? new ClassToken
                {
                    Document = TestDocument,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, value.Length + 2),
                    Value = value
                }
                : new IdToken
                {
                    Document = TestDocument,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, value.Length + 2),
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
                    Assert.That(attribute.Value, Is.EqualTo(new StaticAttributeValue(value)));
                    Assert.That(attribute.MustEscape, Is.False);
                }
            );
        }
    }

    [TestFixture]
    internal sealed class AttributeExpansionTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldPreserveExpressionAndSource()
        {
            ExpressionSyntax expression = SyntaxFactory.ParseExpression("additionalAttributes");
            AndAttributesToken token = new()
            {
                Document = TestDocument,
                Start = new SourceLocation(3, 5),
                End = new SourceLocation(3, 38),
                Expression = expression
            };

            AttributeExpansion expansion = AttributeExpansion.Parse(token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expansion.Source, Is.EqualTo(Source(3, 5, 38)));
                    Assert.That(expansion.Expression, Is.SameAs(expression));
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
                "section.card#content(title=model.Title hidden)&attributes(additional)/"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 8)));
                    Assert.That(node.Name, Is.EqualTo(new StaticElementName("section")));
                    Assert.That(node.Attributes, Has.Count.EqualTo(4));
                    Assert.That(node.AdditionalAttributes, Has.Count.EqualTo(1));
                    Assert.That(node.IsSelfClosing, Is.True);
                    Assert.That(node.Body, Is.SameAs(Block.Empty));
                }
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Attributes[0], Is.EqualTo(new ElementAttribute(Source(1, 8, 13), "class", new StaticAttributeValue("card"), false)));
                    Assert.That(node.Attributes[1], Is.EqualTo(new ElementAttribute(Source(1, 13, 21), "id", new StaticAttributeValue("content"), false)));
                    Assert.That(node.Attributes[2].Name, Is.EqualTo("title"));
                    Assert.That(((ExpressionAttributeValue) node.Attributes[2].Value).Expression.ToFullString(), Is.EqualTo("model.Title"));
                    Assert.That(node.Attributes[2].MustEscape, Is.True);
                    Assert.That(node.Attributes[3].Name, Is.EqualTo("hidden"));
                    Assert.That(((ExpressionAttributeValue) node.Attributes[3].Value).Expression.ToFullString(), Is.EqualTo("\"hidden\""));
                    Assert.That(node.Attributes[3].MustEscape, Is.False);
                    Assert.That(node.AdditionalAttributes[0].Expression.ToFullString(), Is.EqualTo("additional"));
                }
            );
        }

        [TestCase(".card", "class", "card")]
        [TestCase("#content", "id", "content")]
        public static void Parse_ShouldUseDivForShorthandElement(string input, string attributeName, string attributeValue)
        {
            ElementNode node = AssertParses<ElementNode>(input);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Name, Is.EqualTo(new StaticElementName("div")));
                    Assert.That(node.Attributes, Is.EqualTo(new[]
                    {
                        new ElementAttribute(Source(1, 1, input.Length + 1), attributeName, new StaticAttributeValue(attributeValue), false)
                    }));
                    Assert.That(node.AdditionalAttributes, Is.Empty);
                    Assert.That(node.IsSelfClosing, Is.False);
                    Assert.That(node.Body, Is.SameAs(Block.Empty));
                }
            );
        }

        [Test]
        public static void Parse_ShouldCreateDynamicElementName()
        {
            ElementNode node = AssertParses<ElementNode>("#{componentTag}/");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 16)));
                    Assert.That(node.Name, Is.TypeOf<DynamicElementName>());
                    Assert.That(((DynamicElementName) node.Name).Expression.ToFullString(), Is.EqualTo("componentTag"));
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

            Assert.That(child.Name, Is.EqualTo(new StaticElementName("p")));
            Assert.That(AssertSingle<TextNode>(child.Body).Value, Is.EqualTo("Body"));
        }

        [Test]
        public static void Parse_ShouldParseBlockExpansion()
        {
            ElementNode
                node = AssertParses<ElementNode>("section: p Body"),
                child = AssertSingle<ElementNode>(node.Body);

            Assert.That(child.Name, Is.EqualTo(new StaticElementName("p")));
            Assert.That(AssertSingle<TextNode>(child.Body).Value, Is.EqualTo("Body"));
        }

        [Test]
        public static void Parse_ShouldParsePipelessBody()
        {
            ElementNode node = AssertParses<ElementNode>("script.\n  first line\n  second #{value}");

            Assert.That(node.Body.Nodes, Has.Count.EqualTo(2));
            Assert.That(node.Body.Nodes[0], Is.TypeOf<TextNode>());
            Assert.That(((TextNode) node.Body.Nodes[0]).Value, Is.EqualTo("  first line\n  second "));
            Assert.That(node.Body.Nodes[1], Is.TypeOf<ExpressionNode>());
            Assert.That(((ExpressionNode) node.Body.Nodes[1]).Expression.ToFullString(), Is.EqualTo("value"));
        }

        [Test]
        public static void Parse_ShouldParseInterpolatedElement()
        {
            ElementNode
                node = AssertParses<ElementNode>("p Before #[strong(data-kind=kind) important #{name}] after"),
                interpolation = (ElementNode) node.Body.Nodes[1];

            Assert.That(node.Body.Nodes, Has.Count.EqualTo(3));
            Assert.That(((TextNode) node.Body.Nodes[0]).Value, Is.EqualTo("Before "));

            Assert.That(interpolation.Name, Is.EqualTo(new StaticElementName("strong")));
            Assert.That(interpolation.Attributes, Has.Count.EqualTo(1));
            Assert.That(interpolation.Body.Nodes, Has.Count.EqualTo(2));
            Assert.That(((TextNode) interpolation.Body.Nodes[0]).Value, Is.EqualTo("important "));
            Assert.That(((ExpressionNode) interpolation.Body.Nodes[1]).Expression.ToFullString(), Is.EqualTo("name"));

            Assert.That(((TextNode) node.Body.Nodes[2]).Value, Is.EqualTo(" after"));
        }

        [Test]
        public static void Parse_ShouldParseNestedInterpolatedElement()
        {
            ElementNode
                node = AssertParses<ElementNode>("p #[strong: em Text]"),
                strong = (ElementNode) node.Body.Nodes[0],
                emphasis = AssertSingle<ElementNode>(strong.Body);

            Assert.That(strong.Name, Is.EqualTo(new StaticElementName("strong")));
            Assert.That(emphasis.Name, Is.EqualTo(new StaticElementName("em")));
            Assert.That(AssertSingle<TextNode>(emphasis.Body).Value, Is.EqualTo("Text"));
        }
    }
}
