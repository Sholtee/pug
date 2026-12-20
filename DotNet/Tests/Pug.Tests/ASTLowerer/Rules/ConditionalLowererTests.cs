/********************************************************************************
* ConditionalLowererTests.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Parser;

    [TestFixture]
    internal sealed class ConditionalLowererTests : LowererTestsBase
    {
        [Test]
        public void Lower_ConditionalChainShouldIncludeAlternativeBranches()
        {
            List<StatementSyntax> output = Lower
            (
                new ConditionalNode
                (
                    default,
                    [
                        new ConditionalBranch(default, CSharp(ParseExpression("firstCondition")), false, new Block(new CommentNode(default, " first", true))),
                        new ConditionalBranch(default, CSharp(ParseExpression("secondCondition")), false, new Block(new CommentNode(default, " second", true))),
                        new ConditionalBranch(default, null, false, new Block(new CommentNode(default, " fallback", true)))
                    ]
                )
            );

            AssertCode(nameof(Lower_ConditionalChainShouldIncludeAlternativeBranches), output);
        }

        [Test]
        public void Lower_ConditionalWithoutAlternativeShouldOmitElseClause()
        {
            List<StatementSyntax> output = Lower
            (
                new ConditionalNode
                (
                    default,
                    [
                        new ConditionalBranch(default, CSharp(IdentifierName("condition")), false, new Block(new CommentNode(default, " body", true)))
                    ]
                )
            );

            AssertCode(nameof(Lower_ConditionalWithoutAlternativeShouldOmitElseClause), output);
        }

        [Test]
        public void Lower_NegatedConditionalShouldWrapCondition()
        {
            List<StatementSyntax> output = Lower
            (
                new ConditionalNode
                (
                    default,
                    [
                        new ConditionalBranch(default, CSharp(IdentifierName("condition")), true, new Block(new CommentNode(default, " body", true)))
                    ]
                )
            );

            IfStatementSyntax conditional = (IfStatementSyntax) output[0];

            Assert.That(conditional.Condition.ToString(), Is.EqualTo("!(condition)"));
        }
    }
}
