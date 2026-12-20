/********************************************************************************
* CaseLowererTests.cs                                                           *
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
    internal sealed class CaseLowererTests : LowererTestsBase
    {
        [Test]
        public void Lower_FallThroughCaseShouldShareFollowingSection()
        {
            List<StatementSyntax> output = Lower
            (
                new CaseNode
                (
                    default,
                    CSharp(IdentifierName("role")),
                    [
                        new CaseSection(default, CSharp(ParseExpression("Role.Owner")), null),
                        new CaseSection(default, CSharp(ParseExpression("Role.Admin")), new Block(new CommentNode(default, " Administrator", true)))
                    ]
                )
            );

            AssertCode(nameof(Lower_FallThroughCaseShouldShareFollowingSection), output);
        }

        [Test]
        public void Lower_DefaultCaseShouldFollowValueCases()
        {
            List<StatementSyntax> output = Lower
            (
                new CaseNode
                (
                    default,
                    CSharp(IdentifierName("role")),
                    [
                        new CaseSection(default, null, new Block(new CommentNode(default, " Guest", true))),
                        new CaseSection(default, CSharp(ParseExpression("Role.User")), new Block(new CommentNode(default, " User", true)))
                    ]
                )
            );

            AssertCode(nameof(Lower_DefaultCaseShouldFollowValueCases), output);
        }

        [Test]
        public void Lower_TrailingFallThroughCaseShouldCreateEmptySection()
        {
            List<StatementSyntax> output = Lower
            (
                new CaseNode
                (
                    default,
                    CSharp(IdentifierName("role")),
                    [
                        new CaseSection(default, CSharp(ParseExpression("Role.User")), null)
                    ]
                )
            );

            AssertCode(nameof(Lower_TrailingFallThroughCaseShouldCreateEmptySection), output);
        }

        [Test]
        public void Lower_TrailingDefaultCaseWithoutBodyShouldCreateEmptySection()
        {
            List<StatementSyntax> output = Lower
            (
                new CaseNode
                (
                    default,
                    CSharp(IdentifierName("role")),
                    [
                        new CaseSection(default, CSharp(ParseExpression("Role.User")), new Block(new CommentNode(default, " User", true))),
                        new CaseSection(default, null, null)
                    ]
                )
            );

            AssertCode(nameof(Lower_TrailingDefaultCaseWithoutBodyShouldCreateEmptySection), output);
        }
    }
}
