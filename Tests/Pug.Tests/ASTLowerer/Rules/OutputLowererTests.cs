/********************************************************************************
* OutputLowererTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Parser;

    [TestFixture]
    internal sealed class OutputLowererTests : LowererTestsBase
    {
        #region Private
        private static TextNode CreateLiteral(string value) => new
        (
            default,
            CSharp(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal(value))),
            false
        );

        private static TextNode CreateRendered(string expression, bool mustEscape) => new
        (
            default,
            CSharp(ParseExpression(expression)),
            mustEscape
        );
        #endregion

        [Test]
        public void Lower_StaticTextShouldWriteTrustedContent()
        {
            List<StatementSyntax> output = Lower(CreateLiteral("Text content"));

            AssertCode(nameof(Lower_StaticTextShouldWriteTrustedContent), output);
        }

        [TestCase(true, "Escaped")]
        [TestCase(false, "Trusted")]
        public void Lower_RenderedExpressionShouldUseRequestedEscapingMode(bool mustEscape, string fixture)
        {
            List<StatementSyntax> output = Lower(CreateRendered("expression", mustEscape));

            AssertCode($"{nameof(Lower_RenderedExpressionShouldUseRequestedEscapingMode)}.{fixture}", output);
        }

        // Generated C# is reparsed by source generators, so the cast must retain the complete source operand.
        [TestCase("1 + 2", true)]
        [TestCase("true ? 1 : 2", false)]
        [TestCase("null ?? \"fallback\"", true)]
        public static void Lower_ShouldPreserveRenderedExpressionGroupingAfterSerialization(string expression, bool mustEscape)
        {
            List<StatementSyntax> output = Lower
            (
                CreateRendered(expression, mustEscape)
            );
            StatementSyntax serialized = ParseStatement(output[0].NormalizeWhitespace().ToFullString());
            CastExpressionSyntax cast = serialized.DescendantNodes().OfType<CastExpressionSyntax>().Single();

            Assert.That(cast.Expression, Is.TypeOf<ParenthesizedExpressionSyntax>());
            Assert.That(((ParenthesizedExpressionSyntax) cast.Expression).Expression.IsEquivalentTo(ParseExpression(expression)), Is.True);
        }

        [Test]
        public void Lower_AdjacentTextNodesShouldBatchByEscapingMode()
        {
            List<StatementSyntax> output = Lower
            (
                new Block
                (
                    CreateLiteral("Text "),
                    CreateRendered("expression", true),
                    CreateLiteral(" and "),
                    CreateRendered("trustedMarkup", false),
                    CreateRendered("moreTrustedMarkup", false),
                    CreateLiteral(" after")
                )
            );

            AssertCode(nameof(Lower_AdjacentTextNodesShouldBatchByEscapingMode), output);
        }

        // Piped text can contain interpolated tags, as in "| Before #[span] after".
        [Test]
        public void Lower_OutputNodeShouldPreserveNestedNodeOrder()
        {
            OutputNode node = new
            (
                default,
                new Block
                (
                    CreateLiteral("Before "),
                    new ElementNode
                    (
                        default,
                        CSharp(LiteralExpression(SyntaxKind.StringLiteralExpression, Literal("span"))),
                        [],
                        false,
                        Block.Empty
                    ),
                    CreateLiteral(" after")
                )
            );

            List<StatementSyntax> output = Lower(node);

            AssertCode(nameof(Lower_OutputNodeShouldPreserveNestedNodeOrder), output);
        }

        [Test]
        public void Lower_TextFollowingTemplateCodeShouldStartNewWriteCall()
        {
            List<StatementSyntax> output = Lower
            (
                new Block
                (
                    new CodeNode(default, CSharp(SingletonList(ParseStatement("htmlWriter.WriteContent(\"manual\");")))),
                    CreateLiteral("generated")
                )
            );

            AssertCode(nameof(Lower_TextFollowingTemplateCodeShouldStartNewWriteCall), output);
        }

        [Test]
        public void Lower_EmptyOutputNodeShouldProduceNoStatements()
        {
            Assert.That(Lower(new OutputNode(default, Block.Empty)), Is.Empty);
        }
    }
}
