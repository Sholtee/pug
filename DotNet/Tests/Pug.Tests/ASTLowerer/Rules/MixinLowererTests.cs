/********************************************************************************
* MixinLowererTests.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Lexer;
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
                    SourceArguments = [new CSharpSyntax<ArgumentSyntax>(arguments.Arguments[0], null)]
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

        [TestCase("button-primary")]
        [TestCase("class")]
        [TestCase("await")]
        public static void Lower_ShouldSerializeMixinDeclarationWithMatchingCall(string name)
        {
            List<StatementSyntax> output = Lower
            (
                new Block
                (
                    new MixinDeclarationNode(default, name, null, Block.Empty),
                    new MixinCallNode(default, name, null, Block.Empty)
                )
            );
            BlockSyntax serialized = (BlockSyntax) ParseStatement
            (
                Microsoft.CodeAnalysis.CSharp.SyntaxFactory.Block(output).NormalizeWhitespace().ToFullString()
            );
            LocalFunctionStatementSyntax declaration = (LocalFunctionStatementSyntax) serialized.Statements[0];
            InvocationExpressionSyntax call = serialized.Statements[1].DescendantNodes().OfType<InvocationExpressionSyntax>().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(serialized.ContainsDiagnostics, Is.False);
                    Assert.That(call.Expression.ToString(), Is.EqualTo(declaration.Identifier.ValueText));
                }
            );
        }

        [TestCase("item-one", "item_one")]
        [TestCase("item-one", "item--one")]
        public static void Lower_ShouldPreserveDistinctMixinNames(string first, string second)
        {
            List<StatementSyntax> output = Lower
            (
                new Block
                (
                    new MixinDeclarationNode(default, first, null, Block.Empty),
                    new MixinDeclarationNode(default, second, null, Block.Empty),
                    new MixinCallNode(default, first, null, Block.Empty),
                    new MixinCallNode(default, second, null, Block.Empty)
                )
            );
            string[] declarations = output.OfType<LocalFunctionStatementSyntax>()
                .Select(static declaration => declaration.Identifier.ValueText)
                .ToArray();
            string[] calls = output.OfType<ExpressionStatementSyntax>()
                .SelectMany(static statement => statement.DescendantNodes().OfType<InvocationExpressionSyntax>())
                .Select(static call => call.Expression.ToString())
                .ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(declarations, Is.Unique);
                    Assert.That(calls, Is.EqualTo(declarations));
                }
            );
        }

        [Test]
        public static void Lower_ShouldUseConfiguredPrefixForEncodedMixinName()
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            LoweringContext context = new
            (
                rules,
                LoweringRequest.CreateForSourceGeneration
                (
                    SourceTypes.PageData,
                    "Page.pug",
                    new CodeGenerationOptions
                    {
                        InternalVariableNamePrefix = "_custom_"
                    }
                ),
                [],
                null,
                DocumentMode.NonTerse
            );
            List<StatementSyntax> output = [];

            rules.Lower
            (
                new MixinDeclarationNode(default, "button-primary", null, Block.Empty),
                context,
                output
            );

            Assert.That(((LocalFunctionStatementSyntax) output[0]).Identifier.ValueText, Does.StartWith("_custom_"));
        }
    }
}
