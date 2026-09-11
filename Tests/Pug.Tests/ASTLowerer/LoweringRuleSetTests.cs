/********************************************************************************
* LoweringRuleSetTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    using Parser;
    using Properties;

    [TestFixture]
    internal sealed class LoweringRuleSetTests : LowererTestsBase
    {
        private sealed class TestLowerer : ILoweringRuleRegistrar
        {
            public TestLowerer()
            {
            }

            public LoweringRuleSet Register(LoweringRuleSet rules) =>
                rules.Register<DoctypeNode>(static (_, _, _) => { });
        }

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
            LowerNodeDelegate<Node> duplicate = static (_, _, _) => { };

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
        public void Register_ShouldReturnNewRuleSet()
        {
            LoweringRuleSet rules = new();

            Assert.That(rules.Register<DoctypeNode>(static (_, _, _) => { }), Is.Not.SameAs(rules));
        }

        [Test]
        public void RegisterLowerer_ShouldRegisterItsRules()
        {
            LoweringRuleSet rules = new LoweringRuleSet().Register<TestLowerer>();

            Assert.DoesNotThrow(() => rules.Lower(new DoctypeNode(default, DocType.Html), CreateContext(rules), []));
        }

        [Test]
        public void Register_ShouldLeaveOriginalRuleSetUnchanged()
        {
            LoweringRuleSet rules = new();
            _ = rules.Register<DoctypeNode>(static (_, _, _) => { });

            DoctypeNode node = new(default, DocType.Html);

            Assert.Throws<InvalidOperationException>(() => rules.Lower(node, CreateContext(rules), []));
        }

        [Test]
        public void Register_ShouldAddRuleToReturnedRuleSet()
        {
            LoweringRuleSet rules = new();
            rules = rules.Register<DoctypeNode>(static (_, _, _) => { });

            Assert.DoesNotThrow(() => rules.Lower(new DoctypeNode(default, DocType.Html), CreateContext(rules), []));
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
            bool wasInvoked = false;

            rules = rules.Register<DoctypeNode>((_, _, _) =>
            {
                wasInvoked = true;
            });

            rules.Lower(new DoctypeNode(default, DocType.Html), CreateContext(rules), []);

            Assert.That(wasInvoked, Is.True);
        }

        [Test]
        public void Lower_ShouldPassNodeToRegisteredRule()
        {
            LoweringRuleSet rules = new();
            DoctypeNode node = new(default, DocType.Html), loweredNode = null!;

            rules = rules.Register<DoctypeNode>((actualNode, _, _) => loweredNode = actualNode);

            rules.Lower(node, CreateContext(rules), []);

            Assert.That(loweredNode, Is.SameAs(node));
        }

        [Test]
        public void Lower_ShouldPassContextToRegisteredRule()
        {
            LoweringRuleSet rules = new();
            LoweringContext loweringContext = null!;

            rules = rules.Register<DoctypeNode>((_, actualContext, _) => loweringContext = actualContext);
            LoweringContext context = CreateContext(rules);

            rules.Lower(new DoctypeNode(default, DocType.Html), context, []);

            Assert.That(loweringContext, Is.SameAs(context));
        }

        [Test]
        public void Lower_ShouldPassOutputToRegisteredRule()
        {
            LoweringRuleSet rules = new();
            IList<StatementSyntax> loweredOutput = null!;

            rules = rules.Register<DoctypeNode>((_, _, actualOutput) => loweredOutput = actualOutput);
            List<StatementSyntax> output = [];

            rules.Lower(new DoctypeNode(default, DocType.Html), CreateContext(rules), output);

            Assert.That(loweredOutput, Is.SameAs(output));
        }

        [Test]
        public void Lower_ShouldDispatchByExactRuntimeType()
        {
            LoweringRuleSet rules = new();
            rules = rules.Register<Node>(static (_, _, _) => { });
            DoctypeNode node = new(default, DocType.Html);

            Assert.Throws<InvalidOperationException>(() => rules.Lower(node, CreateContext(rules), []));
        }

        [Test]
        public void Lower_ShouldReportMissingRegistrationWithNodeAndSource()
        {
            LoweringRuleSet rules = new();
            DoctypeNode node = new(default, DocType.Html);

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
