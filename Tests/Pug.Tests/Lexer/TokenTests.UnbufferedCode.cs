/********************************************************************************
* TokenTests.UnbufferedCode.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class UnbufferedCodeTokenTests : TokenTest
    {
        [TestCase("- var x = 10")]
        [TestCase("-   var x = 10")]
        [TestCase("-\tvar x = 10")]
        [TestCase("- var x = 10 ")]
        [TestCase("- var x = 10\t")]
        [TestCase("- var x = 10;")]
        public static void TryTokenize_ShouldParseInlineStatement(string input)
        {
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(1));
            Assert.That(token.Statements[0].Syntax, Is.TypeOf<LocalDeclarationStatementSyntax>());
            LocalDeclarationStatementSyntax statement = (LocalDeclarationStatementSyntax) token.Statements[0].Syntax;
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(statement.Declaration.ToString(), Is.EqualTo("var x = 10"));
                    Assert.That(statement.SemicolonToken.IsMissing, Is.False);
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldTerminateAfterLineComment()
        {
            using SourceReader source = new(new StringReader("- Foo() // comment"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(1));
            Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("Foo() // comment\n;"));
        }

        [TestCase("", "\n")]
        [TestCase("", "\r\n")]
        [TestCase(" \t", "\n")]
        [TestCase(" \t", "\r\n")]
        public static void TryTokenize_ShouldStopInlineBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            string line = "- var x = 10" + trailingWhitespace;
            using SourceReader source = new(new StringReader(line + lineBreak + "p= x"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            SourceLocation end = new(1, line.Length + 1);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new(1, 1), end)));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, lineBreak.Length + 4).ToString(), Is.EqualTo(lineBreak + "p= x"));
                }
            );
        }

        [TestCase("- if (condition)", typeof(IfStatementSyntax))]
        [TestCase("- while (condition)", typeof(WhileStatementSyntax))]
        public static void TryTokenize_ShouldAllowEmptyEmbeddedStatement(string input, Type statementType)
        {
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(1));
            Assert.That(token.Statements[0].Syntax, Is.TypeOf(statementType));
            StatementSyntax? embedded = token.Statements[0].Syntax switch
            {
                IfStatementSyntax statement => statement.Statement,
                WhileStatementSyntax statement => statement.Statement,
                _ => null
            };
            Assert.That(embedded, Is.TypeOf<EmptyStatementSyntax>());
        }

        [Test]
        public static void TryTokenize_ShouldRetainInlineStatements()
        {
            using SourceReader source = new(new StringReader("- Foo(); Bar()"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("Foo();"));
                    Assert.That(token.Statements[1].Syntax.ToString(), Is.EqualTo("Bar()\n;"));
                }
            );
        }

        [TestCase("- ;", 1)]
        [TestCase("- ;;", 2)]
        [TestCase("- Foo(); ;", 2)]
        public static void TryTokenize_ShouldPreserveExplicitEmptyStatements(string input, int expectedCount)
        {
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(expectedCount));
            Assert.That(token.Statements[^1].Syntax, Is.TypeOf<EmptyStatementSyntax>());
        }

        [Test]
        public static void TryTokenize_ShouldMapInlineStatementSpans()
        {
            using SourceReader source = new(new StringReader("- Foo(); Bar()"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Statements[0].SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new(1, 3), new(1, 9))));
                    Assert.That(token.Statements[1].SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new(1, 10), new(1, 15))));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldParseBlockStatements(string lineBreak)
        {
            string input = "-" + lineBreak + "  var title = \"Pug\";" + lineBreak + "  Render(title);";
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("var title = \"Pug\";"));
                    Assert.That(token.Statements[1].Syntax.ToString(), Is.EqualTo("Render(title);"));
                }
            );
        }

        [TestCase("\n", 0)]
        [TestCase("\r\n", 0)]
        [TestCase("\n", 2)]
        [TestCase("\r\n", 2)]
        public static void TryTokenize_ShouldStopBlockAtCurrentIndentation(string lineBreak, int currentIndent)
        {
            string remainder = lineBreak + new string(' ', currentIndent) + "p";
            using SourceReader source = new(new StringReader("-" + lineBreak + "    Foo();" + remainder));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(currentIndent);

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(state);
            SourceLocation end = new(2, 11);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new(1, 1), end)));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldAllowBlankBlockLines()
        {
            using SourceReader source = new(new StringReader("-\n  Foo();\n\n \t\n  Bar();"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("Foo();"));
                    Assert.That(token.Statements[1].Syntax.ToString(), Is.EqualTo("Bar();"));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldNotEstablishIndentCharacter()
        {
            using SourceReader source = new(new StringReader("-\n\tRender();"));
            LexerState state = CreateStateFor(source);

            AssertTokenizes<UnbufferedCodeToken>(state);

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldPreserveBlockFormatting(string lineBreak)
        {
            using SourceReader source = new(new StringReader("-" + lineBreak + "      if (enabled)" + lineBreak + "        Render(title);"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(1));
            Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("if (enabled)" + lineBreak + "        Render(title);"));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldMapBlockStatementSpans(string lineBreak)
        {
            using SourceReader source = new(new StringReader("-" + lineBreak + "  Foo();" + lineBreak + "    Bar();"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Statements[0].SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new(2, 3), new(2, 9))));
                    Assert.That(token.Statements[1].SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new(3, 5), new(3, 11))));
                }
            );
        }

        [TestCase("-\n  var x = 10", 2, 13)]
        [TestCase("-\r\n  var x = 10", 2, 13)]
        [TestCase("- var x =", 1, 10)]
        [TestCase("- // comment", 1, 3)]
        [TestCase("- /* comment */", 1, 3)]
        [TestCase("-\n  // comment", 2, 13)]
        [TestCase("- using System;", 1, 15)]
        [TestCase("- class C {}", 1, 3)]
        public static void TryTokenize_ShouldReportInvalidCSharp(string input, int expectedLine, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.UnbufferedCodeToken_InvalidCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
                }
            );
        }

        [TestCase("-", 1, 2)]
        [TestCase("- ", 1, 3)]
        [TestCase("-\t", 1, 3)]
        [TestCase("-\n", 2, 1)]
        [TestCase("-\n  \n", 3, 1)]
        [TestCase("-\n  \n  \n", 4, 1)]
        [TestCase("-\ntext", 1, 2)]
        public static void TryTokenize_ShouldReportEmptyCode(string input, int expectedLine, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.UnbufferedCodeToken_InvalidCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReportMixedBlockIndentation()
        {
            using SourceReader source = new(new StringReader("-\n \tFoo();"));

            SourceDiagnostic error = AssertReportsError<UnbufferedCodeToken>(CreateStateFor(source));

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 2)));
        }

        [TestCase("- var x =")]
        [TestCase("-\n  var x = 10")]
        [TestCase("-\n \tFoo();")]
        public static void TryTokenize_ShouldLeaveInvalidCodeUnconsumed(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertReportsError<UnbufferedCodeToken>(CreateStateFor(source));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("=")]
        [TestCase("!= html")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectOtherTokens(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<UnbufferedCodeToken>(CreateStateFor(source));
        }
    }
}
