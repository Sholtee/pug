/********************************************************************************
* TokenTests.UnbufferedCode.cs                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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

        // A trailing C# line comment must not consume the statement terminator for the Pug code line.
        [Test]
        public static void TryTokenize_ShouldKeepStatementTerminatedAfterTrailingLineComment()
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
        public static void TryTokenize_ShouldStopInlineStatementBeforeFollowingPugLine(string trailingWhitespace, string lineBreak)
        {
            string line = "- var x = 10" + trailingWhitespace;
            using SourceReader source = new(new StringReader(line + lineBreak + "p= x"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            SourceLocation end = new(1, line.Length + 1);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new SourceLocation(1, 1), end)));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, lineBreak.Length + 4).ToString(), Is.EqualTo(lineBreak + "p= x"));
                }
            );
        }

        // Roslyn represents the missing body of these otherwise valid embedded statements as an empty statement.
        [TestCase("- if (condition)", typeof(IfStatementSyntax))]
        [TestCase("- while (condition)", typeof(WhileStatementSyntax))]
        public static void TryTokenize_ShouldUseEmptyStatementForMissingEmbeddedBody(string input, Type statementType)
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
        public static void TryTokenize_ShouldRetainMultipleInlineStatements()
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
        public static void TryTokenize_ShouldRetainExplicitEmptyStatements(string input, int expectedCount)
        {
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(expectedCount));
            Assert.That(token.Statements[^1].Syntax, Is.TypeOf<EmptyStatementSyntax>());
        }

        [Test]
        public static void TryTokenize_ShouldRetainIndividualInlineStatementSourceSpans()
        {
            using SourceReader source = new(new StringReader("- Foo(); Bar()"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token.Statements[0].SourceSpan,
                        Is.EqualTo
                        (
                            new SourceSpan
                            (
                                source.Document,
                                new SourceLocation(1, 3),
                                new SourceLocation(1, 9)
                            )
                        )
                    );
                    Assert.That
                    (
                        token.Statements[1].SourceSpan,
                        Is.EqualTo
                        (
                            new SourceSpan
                            (
                                source.Document,
                                new SourceLocation(1, 10),
                                new SourceLocation(1, 15)
                            )
                        )
                    );
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldParseMultipleBlockStatements(string lineBreak)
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
        public static void TryTokenize_ShouldLeaveFollowingLineAtCurrentIndentationUnconsumed(string lineBreak, int currentIndent)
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
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(source.Document, new SourceLocation(1, 1), end)));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldIgnoreBlankBlockLines()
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

        // Code-block indentation is content-local and must not select the lexer's indentation character.
        [Test]
        public static void TryTokenize_ShouldNotEstablishIndentCharacterFromBlock()
        {
            using SourceReader source = new(new StringReader("-\n\tRender();"));
            LexerState state = CreateStateFor(source);

            AssertTokenizes<UnbufferedCodeToken>(state);

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldPreserveNestedBlockFormatting(string lineBreak)
        {
            using SourceReader source = new(new StringReader("-" + lineBreak + "      if (enabled)" + lineBreak + "        Render(title);"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(1));
            Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("if (enabled)" + lineBreak + "        Render(title);"));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldRetainIndividualBlockStatementSourceSpans(string lineBreak)
        {
            using SourceReader source = new(new StringReader("-" + lineBreak + "  Foo();" + lineBreak + "    Bar();"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.That(token.Statements, Has.Count.EqualTo(2));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token.Statements[0].SourceSpan,
                        Is.EqualTo
                        (
                            new SourceSpan
                            (
                                source.Document,
                                new SourceLocation(2, 3),
                                new SourceLocation(2, 9)
                            )
                        )
                    );
                    Assert.That
                    (
                        token.Statements[1].SourceSpan,
                        Is.EqualTo
                        (
                            new SourceSpan
                            (
                                source.Document,
                                new SourceLocation(3, 5),
                                new SourceLocation(3, 11)
                            )
                        )
                    );
                }
            );
        }

        [TestCase("- // comment", 1, 3)]
        [TestCase("- /* comment */", 1, 3)]
        [TestCase("-\n  // comment", 2, 13)]
        [TestCase("-", 1, 2)]
        [TestCase("- ", 1, 3)]
        [TestCase("-\t", 1, 3)]
        [TestCase("-\n", 2, 1)]
        [TestCase("-\n  \n", 3, 1)]
        [TestCase("-\n  \n  \n", 4, 1)]
        [TestCase("-\ntext", 1, 2)]
        public static void TryTokenize_ShouldReportInvalidCodeDiagnosticAtFailureLocation(string input, int expectedLine, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<UnbufferedCodeToken>(CreateStateFor(source));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.UnbufferedCodeToken_InvalidCode));
                    Assert.That(error.Code, Is.EqualTo("PUG013"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReportFirstInvalidBlockIndentationCharacter()
        {
            using SourceReader source = new(new StringReader("-\n \tFoo();"));

            Diagnostic error = AssertReportsError<UnbufferedCodeToken>(CreateStateFor(source));

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 2)));
        }

        [TestCase("- var x =")]
        [TestCase("-\n  var x = 10")]
        [TestCase("-\n \tFoo();")]
        public static void TryTokenize_ShouldLeaveInvalidCodeUnconsumed(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.That(TryTokenize<UnbufferedCodeToken>(CreateStateFor(source)), Is.EqualTo(TokenizationResult.Error));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("=")]
        [TestCase("!= html")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectInputWithoutUnbufferedCodePrefix(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<UnbufferedCodeToken>(CreateStateFor(source));
        }
    }
}
