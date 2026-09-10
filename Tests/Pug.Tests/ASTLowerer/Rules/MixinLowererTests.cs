/********************************************************************************
* MixinLowererTests.cs                                                          *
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
    internal sealed class MixinLowererTests : LowererTestsBase
    {
        [Test]
        public void Lower_DeclarationShouldAppendOptionalCallerBlockParameter()
        {
            List<StatementSyntax> output = Lower
            (
                new MixinDeclarationNode
                (
                    default,
                    "panel",
                    ParseParameterList("(string title)"),
                    new Block(new CommentNode(default, " body", true))
                )
            );

            AssertCode(nameof(Lower_DeclarationShouldAppendOptionalCallerBlockParameter), output);
        }

        [Test]
        public void Lower_DeclarationWithoutParametersShouldCreateCallerBlockParameter()
        {
            List<StatementSyntax> output = Lower
            (
                new MixinDeclarationNode
                (
                    default,
                    "panel",
                    null,
                    new Block(new CommentNode(default, " body", true))
                )
            );

            AssertCode(nameof(Lower_DeclarationWithoutParametersShouldCreateCallerBlockParameter), output);
        }

        [Test]
        public void Lower_CallWithoutArgumentsOrBodyShouldAwaitMixin()
        {
            List<StatementSyntax> output = Lower
            (
                new MixinCallNode(default, "panel", null, Block.Empty)
            );

            AssertCode(nameof(Lower_CallWithoutArgumentsOrBodyShouldAwaitMixin), output);
        }

        [Test]
        public void Lower_CallWithBodyShouldAppendCallback()
        {
            ArgumentListSyntax arguments = ParseArgumentList("(\"Details\")");
            List<StatementSyntax> output = Lower
            (
                new MixinCallNode
                (
                    default,
                    "panel",
                    arguments,
                    new Block(new CommentNode(default, " caller", true))
                )
                {
                    ArgumentExpressions = [CSharp(arguments.Arguments[0].Expression)]
                }
            );

            AssertCode(nameof(Lower_CallWithBodyShouldAppendCallback), output);
        }

        [Test]
        public void Lower_BlockShouldAwaitCallerContent()
        {
            List<StatementSyntax> output = Lower(new MixinBlockNode(default));

            AssertCode(nameof(Lower_BlockShouldAwaitCallerContent), output);
        }
    }
}
