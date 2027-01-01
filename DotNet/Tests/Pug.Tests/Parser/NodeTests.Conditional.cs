/********************************************************************************
* NodeTests.Conditional.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Linq;

using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class ConditionalNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateCompleteConditionalChain()
        {
            ConditionalNode node = AssertParses<ConditionalNode>
            (
                "if model.IsVisible\n  p Visible\nelse if model.CanRender\n  | Pending\nelse\n  p Hidden"
            );

            Assert.That(node.Source, Is.EqualTo(Source(1, 1, 19)));
            Assert.That(node.Branches, Has.Count.EqualTo(3));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Branches[0].Source, Is.EqualTo(Source(1, 1, 19)));
                    Assert.That(node.Branches[0].Condition!.ToFullString(), Is.EqualTo("model.IsVisible"));
                    Assert.That(node.Branches[0].IsNegated, Is.False);
                    Assert.That(AssertSingle<ElementNode>(node.Branches[0].Body).Name.ToFullString(), Is.EqualTo("\"p\""));

                    Assert.That(node.Branches[1].Source, Is.EqualTo(Source(3, 1, 24)));
                    Assert.That(node.Branches[1].Condition!.ToFullString(), Is.EqualTo("model.CanRender"));
                    Assert.That(AssertSingle<OutputNode>(node.Branches[1].Body).Content.Nodes, Has.Count.EqualTo(1));

                    Assert.That(node.Branches[2].Source, Is.EqualTo(Source(5, 1, 5)));
                    Assert.That(node.Branches[2].Condition, Is.Null);
                    Assert.That(AssertSingle<ElementNode>(node.Branches[2].Body).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldLinkBranchesAcrossSilentComments()
        {
            ConditionalNode node = AssertParses<ConditionalNode>
            (
                "if ready: p Yes\n//- note\n\n//- more\nelse if pending: p Wait\n//- fallback\nelse: p No"
            );

            Assert.That(node.Branches, Has.Count.EqualTo(3));
            Assert.That(node.Branches[1].Condition!.ToFullString(), Is.EqualTo("pending"));
            Assert.That(node.Branches[2].Condition, Is.Null);
        }

        [TestCase("if ready: p Yes", "PUG014")]
        [TestCase("if ready", "PUG001", "PUG014")]
        public static void Parse_ShouldRejectElseAfterRenderedComment(string condition, params string[] expectedCodes)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics($"{condition}\n// Visible\nelse: p No");

            Assert.That(diagnostics.Select(static diagnostic => diagnostic.Code), Is.EqualTo(expectedCodes));
            Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(3, 1)));
        }

        [Test]
        public static void Parse_ShouldAllowIfWithoutAlternative()
        {
            ConditionalNode node = AssertParses<ConditionalNode>("if condition: p Body");

            Assert.That(node.Branches, Has.Count.EqualTo(1));
            Assert.That(node.Branches[0].Condition!.ToFullString(), Is.EqualTo("condition"));
            Assert.That(AssertSingle<ElementNode>(node.Branches[0].Body).Name.ToFullString(), Is.EqualTo("\"p\""));
        }

        [Test]
        public static void Parse_ShouldPreserveUnlessConditionAndMarkItNegated()
        {
            ConditionalNode node = AssertParses<ConditionalNode>("unless user.IsAdmin: p Body");

            Assert.That(node.Branches, Has.Count.EqualTo(1));
            Assert.That(node.Branches[0].Condition!.ToFullString(), Is.EqualTo("user.IsAdmin"));
            Assert.That(node.Branches[0].IsNegated, Is.True);
            Assert.That(AssertSingle<ElementNode>(node.Branches[0].Body).Name.ToFullString(), Is.EqualTo("\"p\""));
        }

        [TestCase("if condition", 1, 13)]
        [TestCase("if condition\n//- note\nelse: p No", 2, 1)]
        [TestCase("div\n    if true\np", 3, 1)]
        [TestCase("div\n    if true\n", 3, 1)]
        [TestCase("div\n    if true", 2, 12)]
        [TestCase("div\n  section\n      if true\n  p", 4, 3)]
        public static void Parse_ShouldRequireBranchBody(string input, int line, int column)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(1));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG001"));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(line, column)));
                    Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
        }

        // Later alternatives depend on the incomplete else-if, while a following root statement is independent.
        [Test]
        public static void Parse_ShouldSkipDependentBranchesAfterMissingElseIfBody()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "if ready\n  p Ready\nelse if pending\nelse if other\n  else\nelse\n  else\np Valid\nelse"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(2));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(4, 1)));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(9, 1)));
                    Assert.That(diagnostics[1].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                    Assert.That(diagnostics[1].Code, Is.EqualTo("PUG014"));
                }
            );
        }

        // Abandoning the inner conditional must leave the outer else available, including diagnostics in its body.
        [TestCase("if inner")]
        [TestCase("unless inner")]
        public static void Parse_ShouldPreserveEnclosingBranchAfterMissingNestedBody(string owner)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "if outer\n  " + owner + "\n  else\n    else\nelse\n  else\np Valid\nelse"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(3));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(3, 3)));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(6, 3)));
                    Assert.That(diagnostics[1].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                    Assert.That(diagnostics[2].Location, Is.EqualTo(new SourceLocation(8, 1)));
                    Assert.That(diagnostics[2].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }
    }
}
