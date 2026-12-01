/********************************************************************************
* NodeTests.Case.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class CaseNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateSectionsAndPreserveFallThrough()
        {
            CaseNode node = AssertParses<CaseNode>
            (
                "case state\n  when State.Ready\n  when State.Pending: p Pending\n  default: p Unknown"
            );

            Assert.That(node.Source, Is.EqualTo(Source(1, 1, 11)));
            Assert.That(node.Value.ToFullString(), Is.EqualTo("state"));
            Assert.That(node.Sections, Has.Count.EqualTo(3));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Sections[0].Value!.ToFullString(), Is.EqualTo("State.Ready"));
                    Assert.That(node.Sections[0].Body, Is.Null);

                    Assert.That(node.Sections[1].Value!.ToFullString(), Is.EqualTo("State.Pending"));
                    Assert.That(AssertSingle<ElementNode>(node.Sections[1].Body!).Name.ToFullString(), Is.EqualTo("\"p\""));

                    Assert.That(node.Sections[2].Value, Is.Null);
                    Assert.That(AssertSingle<ElementNode>(node.Sections[2].Body!).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldPreserveFallThroughAcrossSilentComments()
        {
            CaseNode node = AssertParses<CaseNode>
            (
                "case value\n  //- Before\n  when 1\n  //- Between\n    when ignored\n  when 2: p Body\n  //- After"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Sections, Has.Count.EqualTo(2));
                    Assert.That(node.Sections[0].Value!.ToFullString(), Is.EqualTo("1"));
                    Assert.That(node.Sections[0].Body, Is.Null);
                    Assert.That(node.Sections[1].Value!.ToFullString(), Is.EqualTo("2"));
                    Assert.That(AssertSingle<ElementNode>(node.Sections[1].Body!).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRejectRenderedCommentBetweenSections()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "case value\n  when 1\n  // Visible\n  default: p Other"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(1));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG014"));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(3, 3)));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRejectDuplicateDefaultAfterSilentComment()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "case value\n  default: p First\n  //- Between\n  default: p Second"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(1));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG014"));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(4, 3)));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRejectDuplicateDefaultSection()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "case state\n  default: p First\n  default: p Second"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(DefaultToken))));
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG014"));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(3, 3)));
                    Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRequireSectionList()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("case state");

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

        // The missing case body owns its following sections, but not the enclosing conditional's else branch.
        [Test]
        public static void Parse_ShouldPreserveEnclosingBranchAfterMissingSectionList()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "if ready\n  case value\n  when 1\n    p#first#second\n  default\n    p#third#fourth\nelse\n  else\nelse"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(3));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(3, 3)));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(8, 3)));
                    Assert.That(diagnostics[1].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                    Assert.That(diagnostics[2].Location, Is.EqualTo(new SourceLocation(9, 1)));
                    Assert.That(diagnostics[2].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        // An invalid section's else belongs to that rejected owner; the next when remains an independent section.
        [TestCase("if ready", nameof(ConditionToken))]
        [TestCase("each (Item item) in items", nameof(EachToken))]
        public static void Parse_ShouldResumeSectionsAfterRejectedBranchOwner(string owner, string tokenName)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics
            (
                "case value\n  " + owner + "\n    p Body\n  else\n    p#first#second\n  when 1: p#third#fourth\nelse"
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(3));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, tokenName)));
                    Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(6, 18)));
                    Assert.That(diagnostics[1].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(diagnostics[2].Location, Is.EqualTo(new SourceLocation(7, 1)));
                    Assert.That(diagnostics[2].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }
    }
}
