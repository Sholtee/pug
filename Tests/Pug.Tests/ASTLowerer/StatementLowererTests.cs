/********************************************************************************
* StatementLowererTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Parser;

    [TestFixture]
    internal sealed class StatementLowererTests
    {
        #region Private
        private static LoweringContext CreateContext(LoweringRuleSet rules) => new
        (
            rules,
            new LoweringRequest(IdentifierName("PageData")),
            null
        );

        private static List<StatementSyntax> Lower(Node node)
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            List<StatementSyntax> output = [];
            rules.Lower(node, CreateContext(rules), output);
            return output;
        }

        private static string Normalize(SyntaxNode node) => node.NormalizeWhitespace().ToFullString();
        #endregion

        [Test]
        public void Lower_DoctypeShouldWriteDeclaration()
        {
            List<StatementSyntax> output = Lower(new DoctypeNode(default, "html"));

            Assert.That(Normalize(output[0]), Is.EqualTo("htmlWriter.WriteDocType(\"html\", null, null, null);"));
        }

        [Test]
        public void Lower_RenderedCommentShouldWriteComment()
        {
            List<StatementSyntax> output = Lower(new CommentNode(default, " Rendered comment", true));

            Assert.That(Normalize(output[0]), Is.EqualTo("htmlWriter.WriteComment(\" Rendered comment\");"));
        }

        [Test]
        public void Lower_SilentCommentShouldProduceNoStatements()
        {
            Assert.That(Lower(new CommentNode(default, " Silent comment", false)), Is.Empty);
        }

        [Test]
        public void Lower_CodeShouldAppendParsedStatements()
        {
            StatementSyntax
                first = ParseStatement("int count = 0;"),
                second = ParseStatement("count++;");

            List<StatementSyntax> output = Lower
            (
                new CodeNode
                (
                    default,
                    List
                    (
                        new[] { first, second }
                    )
                )
            );

            Assert.Multiple(() =>
            {
                Assert.That(output, Has.Count.EqualTo(2));
                Assert.That(output[0].ToFullString(), Is.EqualTo(first.ToFullString()));
                Assert.That(output[1].ToFullString(), Is.EqualTo(second.ToFullString()));
            });
        }

        [Test]
        public void Lower_WhileShouldRecursivelyLowerBody()
        {
            List<StatementSyntax> output = Lower
            (
                new WhileNode
                (
                    default,
                    ParseExpression("condition"),
                    new Block(new CommentNode(default, " body", true))
                )
            );

            Assert.That
            (
                Normalize(output[0]),
                Is.EqualTo
                (
                    string.Join
                    (
                        Environment.NewLine,
                        "while (condition)",
                        "{",
                        "    htmlWriter.WriteComment(\" body\");",
                        "}"
                    )
                )
            );
        }
    }
}
