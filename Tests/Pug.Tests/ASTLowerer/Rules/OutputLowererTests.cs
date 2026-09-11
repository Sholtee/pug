/********************************************************************************
* OutputLowererTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Lexer;
    using Parser;

    [TestFixture]
    internal sealed class OutputLowererTests : LowererTestsBase
    {
        #region Private
        private sealed record SeparatorNode(SourceSpan Source) : Node(Source);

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

        [Test]
        public void Lower_UnescapedStringLiteralShouldWriteTrustedContent()
        {
            List<StatementSyntax> output = Lower(CreateRendered("\"<strong>raw</strong>\"", false));

            AssertCode(nameof(Lower_UnescapedStringLiteralShouldWriteTrustedContent), output);
        }

        [TestCase(true, "Escaped")]
        [TestCase(false, "Trusted")]
        public void Lower_RenderedExpressionShouldUseRequestedEscapingMode(bool mustEscape, string fixture)
        {
            List<StatementSyntax> output = Lower(CreateRendered("expression", mustEscape));

            AssertCode($"{nameof(Lower_RenderedExpressionShouldUseRequestedEscapingMode)}.{fixture}", output);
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

        [Test]
        public void Lower_OutputNodeShouldPreserveNestedNodeOrder()
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault().Register<SeparatorNode>
            (
                static (_, _, output) => output.Add(ExpressionStatement(IdentifierName("separator")))
            );
            OutputNode node = new
            (
                default,
                new Block
                (
                    CreateLiteral("Before "),
                    CreateRendered("value", true),
                    new SeparatorNode(default),
                    CreateLiteral(" after")
                )
            );

            List<StatementSyntax> output = Lower(node, rules);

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
