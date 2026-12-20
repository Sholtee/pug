/********************************************************************************
* NodeTests.Mixin.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class MixinDeclarationNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateParameterizedDeclaration()
        {
            MixinDeclarationNode node = AssertParses<MixinDeclarationNode>
            (
                "mixin panel(string title)\n  section.panel"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 26)));
                    Assert.That(node.Name, Is.EqualTo("panel"));
                    Assert.That(node.Parameters!.ToFullString(), Is.EqualTo("(string title)"));
                    Assert.That(AssertSingle<ElementNode>(node.Body).Name.ToFullString(), Is.EqualTo("\"section\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldAllowMissingParameters()
        {
            MixinDeclarationNode node = AssertParses<MixinDeclarationNode>("mixin panel: section");

            Assert.That(node.Name, Is.EqualTo("panel"));
            Assert.That(node.Parameters, Is.Null);
        }

        [Test]
        public static void Parse_ShouldRequireBody()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("mixin panel");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG001"));
                    Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
        }
    }

    [TestFixture]
    internal sealed class MixinCallNodeTests : NodeTest
    {
        [TestCase("+panel", null)]
        [TestCase("+panel(\"Details\")", "(\"Details\")")]
        public static void Parse_ShouldPreserveOptionalArguments(string input, string? arguments)
        {
            MixinCallNode node = AssertParses<MixinCallNode>(input);

            Assert.That(node.Name, Is.EqualTo("panel"));
            Assert.That(node.Source, Is.EqualTo(Source(1, 1, input.Length + 1)));
            Assert.That(node.Arguments?.ToFullString(), Is.EqualTo(arguments));
        }

        [Test]
        public static void Parse_ShouldAttachCallerBody()
        {
            MixinCallNode node = AssertParses<MixinCallNode>("+panel\n  p");

            Assert.That(AssertSingle<ElementNode>(node.Body).Name.ToFullString(), Is.EqualTo("\"p\""));
        }

        [Test]
        public static void Parse_ShouldAllowMissingCallerBody()
        {
            MixinCallNode node = AssertParses<MixinCallNode>("+panel");

            Assert.That(node.Body.Nodes, Is.Empty);
        }
    }
}
