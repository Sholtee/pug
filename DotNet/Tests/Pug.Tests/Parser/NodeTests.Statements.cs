/********************************************************************************
* NodeTests.Statements.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class CommentNodeTests : NodeTest
    {
        [TestCase("// Rendered comment", " Rendered comment", true)]
        [TestCase("//- Silent comment", " Silent comment", false)]
        [TestCase("//->", ">", false)]
        [TestCase("//- ignored -- content -", " ignored -- content -", false)]
        public static void Parse_ShouldCreateComment(string input, string value, bool isRendered)
        {
            CommentNode node = AssertParses<CommentNode>(input);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Source, Is.EqualTo(Source(1, 1, input.Length + 1)));
                    Assert.That(node.Value, Is.EqualTo(value));
                    Assert.That(node.IsRendered, Is.EqualTo(isRendered));
                }
            );
        }

        [TestCase("doctype html", ">")]
        [TestCase("doctype html", " nested <!-- comment")]
        [TestCase("doctype html", " early --> end")]
        [TestCase("doctype html", " early --!> end")]
        [TestCase("doctype html", " end <!-")]
        [TestCase("doctype xml", " menu -- desktop")]
        [TestCase("doctype xml", " menu -")]
        [TestCase("doctype strict", " menu -- desktop")]
        [TestCase("", " menu -")]
        public static void Parse_ShouldReportInvalidCommentAtOpeningSlashes(string preamble, string text)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics($"{preamble}\nnav\n  //{text}");

            Assert.That(diagnostics, Has.Length.EqualTo(1));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG025"));
                    Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(3, 3)));
                }
            );
        }

        [Test]
        public static void Parse_ShouldValidateLeadingMixinCommentsInInferredHtmlMode()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("mixin menu\n  // menu -- desktop\n  //> first\nhtml\n  //> second");

            Assert.That(diagnostics, Has.Length.EqualTo(2));
            Assert.That(diagnostics[0].Code, Is.EqualTo("PUG025"));
            Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(3, 3)));
            Assert.That(diagnostics[1].Code, Is.EqualTo("PUG025"));
            Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(5, 3)));
        }

        [Test]
        public static void Parse_ShouldReportDeferredCommentErrorsAfterStatementRecovery()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("// invalid -- comment\nblock");

            Assert.That(diagnostics, Has.Length.EqualTo(2));
            Assert.That(diagnostics[0].Code, Is.EqualTo("PUG014"));
            Assert.That(diagnostics[1].Code, Is.EqualTo("PUG025"));
        }
    }

    [TestFixture]
    internal sealed class CodeNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateCodeNodeFromInlineStatements()
        {
            CodeNode node = AssertParses<CodeNode>("- var value = GetValue();");

            Assert.That(node.Statements, Has.Count.EqualTo(1));
            Assert.That(node.Statements[0].Syntax.NormalizeWhitespace().ToFullString(), Is.EqualTo("var value = GetValue();"));
        }

        [Test]
        public static void Parse_ShouldCreateCodeNodeFromBlockStatements()
        {
            CodeNode node = AssertParses<CodeNode>("-\n  value++;\n  Consume(value);");

            Assert.That(node.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Statements[0].Syntax.NormalizeWhitespace().ToFullString(), Is.EqualTo("value++;"));
                    Assert.That(node.Statements[1].Syntax.NormalizeWhitespace().ToFullString(), Is.EqualTo("Consume(value);"));
                }
            );
        }

        [TestCase("while true\n  div\n    - break\np After", "break", 3, 7)]
        [TestCase("each (int item) in items\n  - if (skip) continue", "continue", 2, 15)]
        [TestCase("mixin item()\r\n  -\r\n    if (skip)\r\n      return;", "return", 4, 7)]
        [TestCase("- [A] break", "break", 1, 7)]
        // Roslyn treats U+0085 as a line break. Pug counts it as a single column.
        [TestCase("- if (true)\u0085break", "break", 1, 13)]
        public static void Parse_ShouldReportEscapingJumpAtKeyword(string input, string keyword, int line, int column)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.That(diagnostics, Has.Length.EqualTo(1));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG024"));
                    Assert.That(diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_EscapingJump, keyword)));
                    Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(line, column)));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRejectGotoEvenWhenTheLabelIsLocal()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("- if (true) goto done; done: ;");

            Assert.That(diagnostics, Has.Length.EqualTo(1));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics[0].Code, Is.EqualTo("PUG024"));
                    Assert.That(diagnostics[0].Message, Is.EqualTo(Resources.Parser_GotoNotAllowed));
                    Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 13)));
                }
            );
        }

        [Test]
        public static void Parse_ShouldContinueAfterEscapingJump()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("- break; continue;\n- return");

            Assert.That(diagnostics, Has.Length.EqualTo(3));
            Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 3)));
            Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(1, 10)));
            Assert.That(diagnostics[2].Location, Is.EqualTo(new SourceLocation(2, 3)));
        }
    }

    [TestFixture]
    internal sealed class WhileNodeTests : NodeTest
    {
        [Test]
        public static void Parse_ShouldCreateWhileLoop()
        {
            WhileNode node = AssertParses<WhileNode>("while enumerator.MoveNext(): p= enumerator.Current");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(node.Condition.ToFullString(), Is.EqualTo("enumerator.MoveNext()"));
                    Assert.That(AssertSingle<ElementNode>(node.Body).Name.ToFullString(), Is.EqualTo("\"p\""));
                }
            );
        }

        [Test]
        public static void Parse_ShouldRequireBody()
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics("while condition");

            Assert.That(diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
            Assert.That(diagnostics[0].Code, Is.EqualTo("PUG001"));
            Assert.That(diagnostics[0].Document, Is.SameAs(TestDocument));
        }
    }

    [TestFixture]
    internal sealed class MixinBlockNodeTests : NodeTest
    {
        [TestCase("mixin panel\n  block", 2)]
        [TestCase("mixin panel\n  mixin inner: p\n  block", 3)]
        public static void Parse_ShouldCreateMixinBlockNode(string input, int line)
        {
            MixinDeclarationNode mixin = AssertParses<MixinDeclarationNode>(input);
            Node node = mixin.Body.Nodes[^1];

            Assert.That(node, Is.TypeOf<MixinBlockNode>());
            Assert.That(node.Source, Is.EqualTo(Source(line, 3, 8)));
        }

        [TestCase("block", 1, 1)]
        [TestCase("mixin panel: block\n+panel: block", 2, 9)]
        public static void Parse_ShouldRejectBlockOutsideMixinDeclaration(string input, int line, int column)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.That(diagnostics, Has.Length.EqualTo(1));
            Assert.That(diagnostics[0].Code, Is.EqualTo("PUG014"));
            Assert.That(diagnostics[0].Location, Is.EqualTo(new SourceLocation(line, column)));
        }

        [TestCase("mixin panel\nblock", 2)]
        [TestCase("mixin panel\n  mixin inner\n  block\nblock", 4)]
        public static void Parse_ShouldRejectBlockAfterMissingMixinBody(string input, int line)
        {
            Diagnostic[] diagnostics = AssertParseDiagnostics(input);

            Assert.That(diagnostics, Has.Length.EqualTo(2));
            Assert.That(diagnostics[0].Code, Is.EqualTo("PUG001"));
            Assert.That(diagnostics[1].Code, Is.EqualTo("PUG014"));
            Assert.That(diagnostics[1].Location, Is.EqualTo(new SourceLocation(line, 1)));
        }
    }
}
