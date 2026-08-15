/********************************************************************************
* NodeTests.Output.cs                                                           *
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
    internal sealed class TextNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldPreserveTokenValueAndSource()
        {
            TextToken token = new()
            {
                Document = TestDocument,
                Start = new SourceLocation(2, 3),
                End = new SourceLocation(2, 8),
                Value = "Hello"
            };

            Assert.That(TextNode.Parse(token), Is.EqualTo(new TextNode(Source(2, 3, 8), "Hello")));
        }
    }

    [TestFixture]
    internal sealed class ExpressionNodeTests : NodeTest
    {
        [TestCase(true)]
        [TestCase(false)]
        public static void Parse_ShouldPreserveExpressionEscapingAndSource(bool mustEscape)
        {
            ExpressionSyntax expression = SyntaxFactory.ParseExpression("model.Value");
            RenderedExpressionToken token = new()
            {
                Document = TestDocument,
                Start = new SourceLocation(2, 3),
                End = new SourceLocation(2, 15),
                Expression = expression,
                MustEscape = mustEscape
            };

            ExpressionNode node = ExpressionNode.Parse(token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(2, 3, 15)));
                    Assert.That(node.Expression, Is.SameAs(expression));
                    Assert.That(node.MustEscape, Is.EqualTo(mustEscape));
                }
            );
        }
    }

    [TestFixture]
    internal sealed class OutputNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldPreserveOrderedOutputContent()
        {
            OutputNode node = AssertParses<OutputNode>("| Hello #{name}; raw !{html}.");

            Assert.That(node.Source, Is.EqualTo(Source(1, 1, 2)));
            Assert.That(node.Content.Nodes, Has.Count.EqualTo(5));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(((TextNode) node.Content.Nodes[0]).Value, Is.EqualTo("Hello "));
                    Assert.That(((ExpressionNode) node.Content.Nodes[1]).Expression.ToFullString(), Is.EqualTo("name"));
                    Assert.That(((ExpressionNode) node.Content.Nodes[1]).MustEscape, Is.True);
                    Assert.That(((TextNode) node.Content.Nodes[2]).Value, Is.EqualTo("; raw "));
                    Assert.That(((ExpressionNode) node.Content.Nodes[3]).Expression.ToFullString(), Is.EqualTo("html"));
                    Assert.That(((ExpressionNode) node.Content.Nodes[3]).MustEscape, Is.False);
                    Assert.That(((TextNode) node.Content.Nodes[4]).Value, Is.EqualTo("."));
                }
            );
        }
    }
}
