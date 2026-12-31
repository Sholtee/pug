/********************************************************************************
* NodeTests.Each.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class EachNodeTests : NodeTest
    {
        [TestCase("each (Item item) in items: p", null)]
        [TestCase("each (Item item, int index) in items: p", "int index")]
        public static void Parse_ShouldPreserveIterationVariables(string input, string? key)
        {
            EachNode node = AssertParses<EachNode>(input);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Value.ToString(), Is.EqualTo("Item item"));
                    Assert.That(node.Key?.ToString(), Is.EqualTo(key));
                    Assert.That(node.Items.ToFullString(), Is.EqualTo("items"));
                    Assert.That(AssertSingle<ElementNode>(node.Body).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [TestCase("each (Item item) in items: p\nelse: span")]
        [TestCase("each (Item item) in items\n  p\n//- note\nelse\n  span")]
        public static void Parse_ShouldAttachElseBody(string input)
        {
            EachNode node = AssertParses<EachNode>(input);

            Assert.That(AssertSingle<ElementNode>(node.Body).Name.ToFullString(), Is.EqualTo("\"p\""));
            Assert.That(AssertSingle<ElementNode>(node.ElseBody!).Name.ToFullString(), Is.EqualTo("\"span\""));
        }

        [Test]
        public static void Parse_ShouldAllowMissingElseBody()
        {
            EachNode node = AssertParses<EachNode>("each (Item item) in items: p");

            Assert.That(node.ElseBody, Is.Null);
        }

        [Test]
        public static void Parse_ShouldRequireLoopBody()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("each (Item item) in items");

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

        // Both alternative forms are dependent during recovery, even though a complete loop only accepts else.
        [TestCase("else")]
        [TestCase("else if ready")]
        public static void Parse_ShouldSkipDependentBranchesAfterMissingLoopBody(string alternative)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "each (Item item) in items\n" + alternative + "\n  else\np Valid\nelse"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(2));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(5, 1)));
                    Assert.That(diagnostics[1].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                    Assert.That(diagnostics[1].Code, Is.EqualTo("PUG014"));
                }
            );
        }

        // A malformed statement inside an established loop body does not abandon the loop's else body.
        [Test]
        public static void Parse_ShouldRecoverWithinTrustworthyBodies()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "each (Item item) in items\n  else\nelse\n  else\np Valid\nelse"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(3));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(4, 3)));
                    Assert.That(diagnostics[2].Location, Is.EqualTo(new SourceLocation(6, 1)));
                    Assert.That(diagnostics, Has.All.Property(nameof(Diagnostic.Message)).EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }
    }
}
