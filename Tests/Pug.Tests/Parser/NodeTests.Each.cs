/********************************************************************************
* NodeTests.Each.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class EachNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateLoopWithKeyAndElseBody()
        {
            EachNode node = AssertParses<EachNode>
            (
                "each (Item item, int index) in items\n  p= item.Name\nelse\n  p Empty"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, 37)));
                    Assert.That(node.Value.ToString(), Is.EqualTo("Item item"));
                    Assert.That(node.Key!.ToString(), Is.EqualTo("int index"));
                    Assert.That(node.Items.ToFullString(), Is.EqualTo("items"));
                    Assert.That(AssertSingle<ElementNode>(node.Body).Name.ToFullString(), Is.EqualTo("\"p\""));
                    Assert.That(AssertSingle<ElementNode>(node.ElseBody!).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldAllowMissingKeyAndElseBody()
        {
            EachNode node = AssertParses<EachNode>("each (Item item) in items: p= item.Name");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Value.ToString(), Is.EqualTo("Item item"));
                    Assert.That(node.Key, Is.Null);
                    Assert.That(node.Items.ToFullString(), Is.EqualTo("items"));
                    Assert.That(node.ElseBody, Is.Null);
                }
            );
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
                    Assert.That(diagnostics[1].Code, Is.EqualTo("PUG015"));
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
