/********************************************************************************
* SimpleStatementLowererTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Parser;

    [TestFixture]
    internal sealed class SimpleStatementLowererTests : LowererTestsBase
    {
        [Test]
        public void Lower_DoctypeShouldWriteDeclaration()
        {
            List<StatementSyntax> output = Lower(new DoctypeNode(default, DocType.Html));

            AssertCode(nameof(Lower_DoctypeShouldWriteDeclaration), output);
        }

        [Test]
        public void Lower_CustomDoctypeShouldWriteRawDeclaration()
        {
            List<StatementSyntax> output = Lower(new DoctypeNode(default, DocType.Parse("custom stuff")));

            AssertCode(nameof(Lower_CustomDoctypeShouldWriteRawDeclaration), output);
        }

        [Test]
        public void Lower_RenderedCommentShouldWriteComment()
        {
            List<StatementSyntax> output = Lower(new CommentNode(default, " Rendered comment", true));

            AssertCode(nameof(Lower_RenderedCommentShouldWriteComment), output);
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
                    CSharp(List
                    (
                        new[] { first, second }
                    ))
                )
            );

            AssertCode(nameof(Lower_CodeShouldAppendParsedStatements), output);
        }

        [Test]
        public void Lower_WhileShouldRecursivelyLowerBody()
        {
            List<StatementSyntax> output = Lower
            (
                new WhileNode
                (
                    default,
                    CSharp(ParseExpression("condition")),
                    new Block(new CommentNode(default, " body", true))
                )
            );

            AssertCode(nameof(Lower_WhileShouldRecursivelyLowerBody), output);
        }
    }
}
