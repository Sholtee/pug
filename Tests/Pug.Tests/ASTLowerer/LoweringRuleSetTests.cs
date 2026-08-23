/********************************************************************************
* LoweringRuleSetTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Globalization;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Parser;
    using Properties;

    [TestFixture]
    internal sealed class LoweringRuleSetTests
    {
        private sealed class TestLowerer : ILoweringRuleRegistrar
        {
            public TestLowerer()
            {
            }

            public LoweringRuleSet Register(LoweringRuleSet rules) =>
                rules.Register<DoctypeNode>(static (_, _, _) => { });
        }

        private static LoweringContext CreateContext(LoweringRuleSet rules) => new
        (
            rules,
            new LoweringRequest(IdentifierName("PageData")),
            null
        );

        [Test]
        public void Register_ShouldReturnNewRuleSet()
        {
            LoweringRuleSet rules = new();

            Assert.That(rules.Register<DoctypeNode>(static (_, _, _) => { }), Is.Not.SameAs(rules));
        }

        [Test]
        public void RegisterLowerer_ShouldRegisterItsRules()
        {
            LoweringRuleSet rules = new LoweringRuleSet().Register<TestLowerer>();

            Assert.DoesNotThrow(() => rules.Lower(new DoctypeNode(default, "html"), CreateContext(rules), []));
        }

        [Test]
        public void Register_ShouldNotModifyOriginalRuleSet()
        {
            LoweringRuleSet
                rules = new(),
                registeredRules = rules.Register<DoctypeNode>(static (_, _, _) => { });

            DoctypeNode node = new(default, "html");

            Assert.Multiple(() =>
            {
                Assert.Throws<InvalidOperationException>(() => rules.Lower(node, CreateContext(rules), []));
                Assert.DoesNotThrow(() => registeredRules.Lower(node, CreateContext(registeredRules), []));
            });
        }

        [Test]
        public void Register_ShouldRejectDuplicateNodeType()
        {
            LoweringRuleSet rules = new();
            rules = rules.Register<DoctypeNode>(static (_, _, _) => { });

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>
            (
                () => rules.Register<DoctypeNode>(static (_, _, _) => { })
            )!;

            Assert.That
            (
                exception.Message,
                Is.EqualTo(string.Format(CultureInfo.InvariantCulture, Resources.LoweringRuleSet_DuplicateRegistration, typeof(DoctypeNode).FullName))
            );
        }

        [Test]
        public void Lower_ShouldInvokeRegisteredRule()
        {
            LoweringRuleSet rules = new();
            DoctypeNode node = new(default, "html");
            List<StatementSyntax> output = [];
            DoctypeNode? loweredNode = null;
            LoweringContext? loweringContext = null;

            rules = rules.Register<DoctypeNode>((actualNode, actualContext, statements) =>
            {
                loweredNode = actualNode;
                loweringContext = actualContext;
                statements.Add(EmptyStatement());
            });
            LoweringContext context = CreateContext(rules);

            rules.Lower(node, context, output);

            Assert.Multiple(() =>
            {
                Assert.That(loweredNode, Is.SameAs(node));
                Assert.That(loweringContext, Is.SameAs(context));
                Assert.That(output, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void Lower_ShouldDispatchByExactRuntimeType()
        {
            LoweringRuleSet rules = new();
            rules = rules.Register<Node>(static (_, _, _) => { });
            DoctypeNode node = new(default, "html");

            Assert.Throws<InvalidOperationException>(() => rules.Lower(node, CreateContext(rules), []));
        }

        [Test]
        public void Lower_ShouldReportMissingRegistrationWithNodeAndSource()
        {
            LoweringRuleSet rules = new();
            DoctypeNode node = new(default, "html");

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>
            (
                () => rules.Lower(node, CreateContext(rules), [])
            )!;

            Assert.That
            (
                exception.Message,
                Is.EqualTo
                (
                    string.Format
                    (
                        CultureInfo.InvariantCulture,
                        Resources.LoweringRuleSet_MissingRegistration,
                        typeof(DoctypeNode).FullName,
                        node.Source
                    )
                )
            );
        }
    }
}
