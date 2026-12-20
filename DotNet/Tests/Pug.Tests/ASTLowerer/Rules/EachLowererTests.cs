/********************************************************************************
* EachLowererTests.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Lexer;
    using Parser;

    [TestFixture]
    internal sealed class EachLowererTests : LowererTestsBase
    {
        #region Private
        private static CSharpSyntax<ParameterSyntax> ParseDeclaration(string declaration) => new
        (
            ParseParameterList($"({declaration})").Parameters[0],
            null
        );
        #endregion

        [Test]
        public void Lower_WithKeyShouldBindValueBeforeKey()
        {
            List<StatementSyntax> output = Lower
            (
                new EachNode
                (
                    default,
                    ParseDeclaration("string value"),
                    ParseDeclaration("int key"),
                    CSharp(IdentifierName("expression")),
                    new Block(new CommentNode(default, " body", true)),
                    null
                )
            );

            AssertCode(nameof(Lower_WithKeyShouldBindValueBeforeKey), output);
        }

        [Test]
        public void Lower_WithoutKeyShouldBindValueDirectly()
        {
            List<StatementSyntax> output = Lower
            (
                new EachNode
                (
                    default,
                    ParseDeclaration("string value"),
                    null,
                    CSharp(IdentifierName("expression")),
                    new Block(new CommentNode(default, " body", true)),
                    null
                )
            );

            AssertCode(nameof(Lower_WithoutKeyShouldBindValueDirectly), output);
        }

        [Test]
        public void Lower_WithElseShouldTrackWhetherSourceHasValues()
        {
            List<StatementSyntax> output = Lower
            (
                new EachNode
                (
                    default,
                    ParseDeclaration("string value"),
                    null,
                    CSharp(IdentifierName("expression")),
                    new Block(new CommentNode(default, " body", true)),
                    new Block(new CommentNode(default, " empty", true))
                )
            );

            AssertCode(nameof(Lower_WithElseShouldTrackWhetherSourceHasValues), output);
        }
    }
}
