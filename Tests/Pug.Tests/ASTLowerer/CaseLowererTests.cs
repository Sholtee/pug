/********************************************************************************
* CaseLowererTests.cs                                                          *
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
    internal sealed class CaseLowererTests : LowererTestsBase
    {
        [Test]
        public void Lower_ShouldGroupFallThroughLabelsAndPlaceDefaultLast()
        {
            List<StatementSyntax> output = Lower
            (
                new CaseNode
                (
                    default,
                    IdentifierName("role"),
                    [
                        new CaseSection(default, ParseExpression("Role.Owner"), null),
                        new CaseSection(default, ParseExpression("Role.Admin"), new Block(new CommentNode(default, " Administrator", true))),
                        new CaseSection(default, null, new Block(new CommentNode(default, " Guest", true))),
                        new CaseSection(default, ParseExpression("Role.User"), new Block(new CommentNode(default, " User", true)))
                    ]
                )
            );

            AssertCode(nameof(Lower_ShouldGroupFallThroughLabelsAndPlaceDefaultLast), output);
        }

        [Test]
        public void Lower_TrailingFallThroughShouldCreateEmptySection()
        {
            List<StatementSyntax> output = Lower
            (
                new CaseNode
                (
                    default,
                    IdentifierName("role"),
                    [
                        new CaseSection(default, ParseExpression("Role.User"), null)
                    ]
                )
            );

            AssertCode(nameof(Lower_TrailingFallThroughShouldCreateEmptySection), output);
        }

        [Test]
        public void Lower_TrailingDefaultWithoutBodyShouldCreateEmptySection()
        {
            List<StatementSyntax> output = Lower
            (
                new CaseNode
                (
                    default,
                    IdentifierName("role"),
                    [
                        new CaseSection(default, ParseExpression("Role.User"), new Block(new CommentNode(default, " User", true))),
                        new CaseSection(default, null, null)
                    ]
                )
            );

            AssertCode(nameof(Lower_TrailingDefaultWithoutBodyShouldCreateEmptySection), output);
        }
    }
}
