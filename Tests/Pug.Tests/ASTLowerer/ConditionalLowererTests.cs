/********************************************************************************
* ConditionalLowererTests.cs                                                   *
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
                        new ConditionalBranch(default, ParseExpression("firstCondition"), new Block(new CommentNode(default, " first", true))),
                        new ConditionalBranch(default, ParseExpression("secondCondition"), new Block(new CommentNode(default, " second", true))),
                        new ConditionalBranch(default, null, new Block(new CommentNode(default, " fallback", true)))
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
                        new ConditionalBranch(default, IdentifierName("condition"), new Block(new CommentNode(default, " body", true)))
                    ]
                )
            );

            AssertCode(nameof(Lower_ConditionalWithoutAlternativeShouldOmitElseClause), output);
        }
    }
}
