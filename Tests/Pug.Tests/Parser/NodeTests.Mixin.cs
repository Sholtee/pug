/********************************************************************************
* NodeTests.Mixin.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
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
        public static void Parse_ShouldCreateDeclarationWithParametersAndBody()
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
        public static void Parse_ShouldRejectReservedBlockParameter()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("mixin panel(string block)\n  div");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Message, Is.EqualTo(Resources.MixinToken_InvalidParameters));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG008"));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 12)));
                    Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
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
        [Test]
        public static void Parse_ShouldCreateCallWithArgumentsAndBody()
        {
            MixinCallNode node = AssertParses<MixinCallNode>
            (
                "+panel(\"Details\")\n  p Caller body"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 18)));
                    Assert.That(node.Name, Is.EqualTo("panel"));
                    Assert.That(node.Arguments!.ToFullString(), Is.EqualTo("(\"Details\")"));
                    Assert.That(AssertSingle<ElementNode>(node.Body).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldAllowMissingArgumentsAndBody()
        {
            MixinCallNode node = AssertParses<MixinCallNode>("+panel");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Name, Is.EqualTo("panel"));
                    Assert.That(node.Arguments, Is.Null);
                    Assert.That(node.Body, Is.SameAs(Block.Empty));
                }
            );
        }
    }
}
