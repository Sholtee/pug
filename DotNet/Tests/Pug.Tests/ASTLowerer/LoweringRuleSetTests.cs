/********************************************************************************
* LoweringRuleSetTests.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using Moq;
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    using Lexer;
    using Parser;
    using Properties;

    [TestFixture]
    internal sealed class LoweringRuleSetTests : LowererTestsBase
    {
        private static IEnumerable<Type> ConcreteNodeTypes => typeof(Node).Assembly
            .GetTypes()
            .Where(static type => !type.IsAbstract && typeof(Node).IsAssignableFrom(type))
            .OrderBy(static type => type.FullName, StringComparer.Ordinal);

        [TestCaseSource(nameof(ConcreteNodeTypes))]
        public void CreateDefault_ShouldRegisterEveryConcreteParserNodeExactlyOnce(Type nodeType)
        {
            LoweringRuleSet rules = LoweringRuleSet.CreateDefault();
            MethodInfo register = typeof(LoweringRuleSet)
                .GetMethods()
                .Single(static method => method.Name is nameof(LoweringRuleSet.Register) && method.GetParameters().Length is 1)
                .MakeGenericMethod(nodeType);
            LowerNodeDelegate<Node> duplicate = Mock.Of<LowerNodeDelegate<Node>>();

            TargetInvocationException exception = Assert.Throws<TargetInvocationException>
            (
                () => register.Invoke(rules, [duplicate])
            )!;

            Assert.That
            (
                exception.InnerException,
                Is.TypeOf<InvalidOperationException>()
                    .With.Message.EqualTo
                    (
                        string.Format
                        (
                            CultureInfo.InvariantCulture,
                            Resources.LoweringRuleSet_DuplicateRegistration,
                            nodeType.FullName
                        )
                    )
            );
        }

        [Test]
        public void RegisterLowerer_ShouldRegisterItsRules()
        {
            LoweringRuleSet rules = new LoweringRuleSet()
                .Register<SimpleStatementLowerer>();
            List<StatementSyntax> output = [];

            rules.Lower
            (
                new CommentNode(default, " comment", true),
                CreateContext(rules),
                output
            );

            Assert.That(output.Single().ToString(), Is.EqualTo("__pug_htmlWriter.WriteComment(\" comment\");"));
        }

        [Test]
        public void Register_ShouldLeaveOriginalRuleSetUnchanged()
        {
            LoweringRuleSet rules = new();
            _ = rules.Register
            (
                Mock.Of<LowerNodeDelegate<DoctypeNode>>()
            );
            DoctypeNode node = new(default, DocType.Html);

            Assert.Throws<InvalidOperationException>(() => rules.Lower(node, CreateContext(rules), []));
        }

        [Test]
        public void Register_ShouldRejectDuplicateNodeType()
        {
            LowerNodeDelegate<DoctypeNode> lower = Mock.Of<LowerNodeDelegate<DoctypeNode>>();
            LoweringRuleSet rules = new LoweringRuleSet()
                .Register(lower);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>
            (
                () => rules.Register(lower)
            )!;

            Assert.That
            (
                exception.Message,
                Is.EqualTo(string.Format(CultureInfo.InvariantCulture, Resources.LoweringRuleSet_DuplicateRegistration, typeof(DoctypeNode).FullName))
            );
        }

        [Test]
        public void Lower_ShouldDispatchToRegisteredRule()
        {
            Mock<LowerNodeDelegate<DoctypeNode>> lower = new();
            LoweringRuleSet rules = new LoweringRuleSet()
                .Register(lower.Object);
            DoctypeNode node = new(default, DocType.Html);
            LoweringContext context = CreateContext(rules);
            List<StatementSyntax> output = [];

            rules.Lower(node, context, output);

            lower.Verify(rule => rule(node, context, output), Times.Once);
        }

        [Test]
        public void Lower_ShouldDispatchByExactRuntimeType()
        {
            LoweringRuleSet rules = new LoweringRuleSet()
                .Register
                (
                    Mock.Of<LowerNodeDelegate<Node>>()
                );
            DoctypeNode node = new(default, DocType.Html);

            Assert.Throws<InvalidOperationException>(() => rules.Lower(node, CreateContext(rules), []));
        }

        [Test]
        public void Lower_ShouldReportMissingRegistrationWithNodeAndSource()
        {
            LoweringRuleSet rules = new();
            DoctypeNode node = new
            (
                new SourceSpan
                (
                    new SourceDocument("Views/Page.pug"),
                    new SourceLocation(1, 1),
                    new SourceLocation(1, 13)
                ),
                DocType.Html
            );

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
