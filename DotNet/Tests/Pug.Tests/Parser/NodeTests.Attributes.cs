/********************************************************************************
* NodeTests.Attributes.cs                                                       *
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
    internal sealed class ElementAttributeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldPreserveExpressionAttributeValue()
        {
            ExpressionSyntax expression = SyntaxFactory.ParseExpression("model.Title");
            AttributeToken token = new()
            {
                SourceSpan = new SourceSpan
                (
                    TestDocument,
                    new SourceLocation(2, 3),
                    new SourceLocation(2, 20)
                ),
                Expression = new CSharpSyntax<ExpressionSyntax>(expression, null),
                MustEscape = true,
                Name = "title"
            };

            DiagnosticBag diagnostics = new();
            ElementAttribute attribute = ElementAttribute.Parse(token, diagnostics);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Is.Empty);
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
                SourceSpan = new SourceSpan
                (
                    TestDocument,
                    new SourceLocation(2, 3),
                    new SourceLocation(2, 11)
                ),
                Expression = CSharpSyntax.Empty,
                MustEscape = false,
                Name = "disabled"
            };

            DiagnosticBag diagnostics = new();
            ElementAttribute attribute = ElementAttribute.Parse(token, diagnostics);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Is.Empty);
                    Assert.That(attribute.Name, Is.EqualTo("disabled"));
                    Assert.That(attribute.Expression, Is.Null);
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
            AttributeToken token = new()
            {
                SourceSpan = new SourceSpan
                (
                    TestDocument,
                    new SourceLocation(3, 5),
                    new SourceLocation(3, 37)
                ),
                Name = "@attributes",
                Expression = new CSharpSyntax<ExpressionSyntax>(expression, null),
                MustEscape = true
            };

            DiagnosticBag diagnostics = new();
            ElementAttributeSpread spread = ElementAttributeSpread.Parse(token, diagnostics);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Is.Empty);
                    Assert.That(spread.Source, Is.EqualTo(Source(3, 5, 37)));
                    Assert.That(spread.Expression?.Syntax, Is.SameAs(expression));
                    Assert.That(spread.MustEscape, Is.True);
                }
            );
        }
    }
}

