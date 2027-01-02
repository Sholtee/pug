/********************************************************************************
* NodeTests.Output.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class TextNodeTests : NodeTest
    {
        [TestCase("= \" \"", true)]
        [TestCase("= \"text\"", false)]
        [TestCase("= 1", false)]
        [TestCase("= value", false)]
        public static void IsWhitespace_ShouldRecognizeOnlyWhitespaceStringLiterals(string source, bool expected)
        {
            TextNode node = AssertParses<TextNode>(source);

            Assert.That(node.IsWhitespace, Is.EqualTo(expected));
        }

        [Test]
        public static void Parse_ShouldCreateTrustedLiteralExpressionAndPreserveSource()
        {
            TextToken token = new()
            {
                SourceSpan = new SourceSpan
                (
                    TestDocument,
                    new SourceLocation(2, 3),
                    new SourceLocation(2, 8)
                ),
                Value = "Hello"
            };

            TextNode node = TextNode.Parse(token);
            LiteralExpressionSyntax expression = (LiteralExpressionSyntax) node.Expression.Syntax;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(2, 3, 8)));
                    Assert.That(node.Expression.SourceSpan, Is.Null);
                    Assert.That(expression.Kind(), Is.EqualTo(SyntaxKind.StringLiteralExpression));
                    Assert.That(expression.Token.ValueText, Is.EqualTo("Hello"));
                    Assert.That(node.MustEscape, Is.False);
                }
            );
        }

        [TestCase(true)]
        [TestCase(false)]
        public static void Parse_ShouldPreserveExpressionEscapingAndSource(bool mustEscape)
        {
            ExpressionSyntax expression = SyntaxFactory.ParseExpression("model.Value");
            RenderedExpressionToken token = new()
            {
                SourceSpan = new SourceSpan
                (
                    TestDocument,
                    new SourceLocation(2, 3),
                    new SourceLocation(2, 15)
                ),
                Expression = new CSharpSyntax<ExpressionSyntax>(expression, null),
                MustEscape = mustEscape
            };

            TextNode node = TextNode.Parse(token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(2, 3, 15)));
                    Assert.That(node.Expression.Syntax, Is.SameAs(expression));
                    Assert.That(node.MustEscape, Is.EqualTo(mustEscape));
                }
            );
        }
    }

    [TestFixture]
    internal sealed class OutputNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldAllowEmptyPipedText()
        {
            OutputNode node = AssertParses<OutputNode>("|");

            Assert.That(node.Content.Nodes, Is.Empty);
        }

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
                    Assert.That(((TextNode) node.Content.Nodes[0]).Expression.ToFullString(), Is.EqualTo("\"Hello \""));
                    Assert.That(((TextNode) node.Content.Nodes[0]).MustEscape, Is.False);
                    Assert.That(((TextNode) node.Content.Nodes[1]).Expression.ToFullString(), Is.EqualTo("name"));
                    Assert.That(((TextNode) node.Content.Nodes[1]).MustEscape, Is.True);
                    Assert.That(((TextNode) node.Content.Nodes[2]).Expression.ToFullString(), Is.EqualTo("\"; raw \""));
                    Assert.That(((TextNode) node.Content.Nodes[2]).MustEscape, Is.False);
                    Assert.That(((TextNode) node.Content.Nodes[3]).Expression.ToFullString(), Is.EqualTo("html"));
                    Assert.That(((TextNode) node.Content.Nodes[3]).MustEscape, Is.False);
                    Assert.That(((TextNode) node.Content.Nodes[4]).Expression.ToFullString(), Is.EqualTo("\".\""));
                    Assert.That(((TextNode) node.Content.Nodes[4]).MustEscape, Is.False);
                }
            );
        }
    }
}
