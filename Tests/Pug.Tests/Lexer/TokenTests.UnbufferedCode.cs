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
    using Exceptions;

    [TestFixture]
    internal sealed class UnbufferedCodeTokenTests : TokenTest
    {
        [TestCase("- var x = 10")]
        [TestCase("-   var x = 10")]
        [TestCase("-\tvar x = 10")]
        [TestCase("- var x = 10 ")]
        [TestCase("- var x = 10\t")]
        [TestCase("- var x = 10;")]
        public static void TryTokenize_ShouldReturnInlineUnbufferedCodeToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(new LexerState(source));
            Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(token.Statements.Count, Is.EqualTo(1));
            Assert.That(token.Statements[0].Syntax, Is.TypeOf<LocalDeclarationStatementSyntax>());
            LocalDeclarationStatementSyntax statement = (LocalDeclarationStatementSyntax) token.Statements[0].Syntax;
            Assert.That(statement.Declaration.ToString(), Is.EqualTo("var x = 10"));
            Assert.That(statement.SemicolonToken.IsMissing, Is.False);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldPlaceSyntheticTerminatorAfterLineComment()
        {
            const string c_input = "- Foo() // comment";

            using SourceReader source = new(new StringReader(c_input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(new LexerState(source));
            Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_input.Length + 1)));
            Assert.That(token.Statements.Count, Is.EqualTo(1));
            Assert.That(token.Statements[0].Syntax, Is.TypeOf<ExpressionStatementSyntax>());
            ExpressionStatementSyntax statement = (ExpressionStatementSyntax) token.Statements[0].Syntax;
            Assert.That(statement.Expression.ToString(), Is.EqualTo("Foo()"));
            Assert.That(statement.SemicolonToken.IsMissing, Is.False);
            Assert.That(statement.ToString(), Is.EqualTo("Foo() // comment\n;"));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("", "\n", TestName = "TryTokenize_ShouldStopInlineBeforeLineBreak_WithLf")]
        [TestCase("", "\r\n", TestName = "TryTokenize_ShouldStopInlineBeforeLineBreak_WithCrLf")]
        [TestCase(" \t", "\n", TestName = "TryTokenize_ShouldStopInlineBeforeLineBreak_WithTrailingWhitespaceAndLf")]
        [TestCase(" \t", "\r\n", TestName = "TryTokenize_ShouldStopInlineBeforeLineBreak_WithTrailingWhitespaceAndCrLf")]
        public static void TryTokenize_ShouldStopInlineBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string c_code = "var x = 10";
            string expectedValue = c_code + trailingWhitespace;
            string input = "- " + expectedValue + lineBreak + "p= x";
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(new LexerState(source));
            Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, expectedValue.Length + 3)));
            Assert.That(token.Statements.Count, Is.EqualTo(1));
            Assert.That(token.Statements[0].Syntax, Is.TypeOf<LocalDeclarationStatementSyntax>());
            LocalDeclarationStatementSyntax statement = (LocalDeclarationStatementSyntax) token.Statements[0].Syntax;
            Assert.That(statement.Declaration.ToString(), Is.EqualTo(c_code));
            Assert.That(statement.SemicolonToken.IsMissing, Is.False);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, expectedValue.Length + 3)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("- if (condition)", typeof(IfStatementSyntax))]
        [TestCase("- while (condition)", typeof(WhileStatementSyntax))]
        public static void TryTokenize_ShouldAllowParserTerminatedEmbeddedEmptyStatement(string input, Type statementType)
        {
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(new LexerState(source));
            Assert.That(token.Statements.Count, Is.EqualTo(1));
            Assert.That(token.Statements[0].Syntax, Is.TypeOf(statementType));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [Test]
        public static void TryTokenize_ShouldRetainEveryInlineStatement()
        {
            const string c_input = "- Foo(); Bar()";
            using SourceReader source = new(new StringReader(c_input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(new LexerState(source));
            Assert.That(token.Statements.Count, Is.EqualTo(2));
            Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("Foo();"));
            Assert.That(token.Statements[1].Syntax.ToString(), Is.EqualTo("Bar()\n;"));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_input.Length + 1)));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldReturnBlockUnbufferedCodeToken_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnBlockUnbufferedCodeToken_WithCrLf")]
        public static void TryTokenize_ShouldReturnBlockUnbufferedCodeToken(string lineBreak)
        {
            string input = "-" + lineBreak + "  var title = \"Pug\";" + lineBreak + "  Render(title);" + lineBreak + "p";
            using SourceReader source = new(new StringReader(input));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(new LexerState(source));
            Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(3, 17)));
            Assert.That(token.Statements.Count, Is.EqualTo(2));
            Assert.That(token.Statements[0].Syntax, Is.TypeOf<LocalDeclarationStatementSyntax>());
            Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("var title = \"Pug\";"));
            Assert.That(token.Statements[1].Syntax, Is.TypeOf<ExpressionStatementSyntax>());
            Assert.That(token.Statements[1].Syntax.ToString(), Is.EqualTo("Render(title);"));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 17)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [Test]
        public static void TryTokenizeBlock_ShouldNotEstablishIndentationCharacter()
        {
            using SourceReader source = new(new StringReader("-\n\tRender();"));
            LexerState state = new(source);

            AssertTokenizes<UnbufferedCodeToken>(state);

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldPreserveBlockSourceFormatting_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldPreserveBlockSourceFormatting_WithCrLf")]
        public static void TryTokenize_ShouldPreserveBlockSourceFormatting(string lineBreak)
        {
            using SourceReader source = new(new StringReader("-" + lineBreak + "      if (enabled)" + lineBreak + "        Render(title);" + lineBreak + "p"));

            UnbufferedCodeToken token = (UnbufferedCodeToken) AssertTokenizes<UnbufferedCodeToken>(new LexerState(source));
            Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(3, 23)));
            Assert.That(token.Statements.Count, Is.EqualTo(1));
            Assert.That(token.Statements[0].Syntax, Is.TypeOf<IfStatementSyntax>());
            Assert.That(token.Statements[0].Syntax.ToString(), Is.EqualTo("if (enabled)" + lineBreak + "        Render(title);"));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 23)));
            Assert.That(source.Read(0, lineBreak.Length + 1).ToString(), Is.EqualTo(lineBreak + "p"));
        }

        [TestCase("-\n  var x = 10", 2, 13)]
        [TestCase("-\r\n  var x = 10", 2, 13)]
        [TestCase("- var x =", 1, 10)]
        [TestCase("- // comment", 1, 3)]
        [TestCase("- /* comment */", 1, 3)]
        [TestCase("-\n  // comment", 2, 13)]
        [TestCase("- using System;", 1, 15)]
        [TestCase("- class C {}", 1, 3)]
        public static void TryTokenize_ShouldThrowForInvalidCSharp(string input, int expectedLine, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>(() => TryTokenize<UnbufferedCodeToken>(new LexerState(source)))!;
            Assert.That(error.Diagnostics[0].Message, Is.EqualTo("Unbuffered code must contain valid C# statements only."));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Peek(0), Is.EqualTo('-'));
        }

        [TestCase("-", 1, 2)]
        [TestCase("- ", 1, 3)]
        [TestCase("-\t", 1, 3)]
        public static void TryTokenize_ShouldThrowWhenDashHasNoCode(string input, int expectedLine, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>(() => TryTokenize<UnbufferedCodeToken>(new LexerState(source)))!;
            Assert.That(error.Diagnostics[0].Message, Is.EqualTo("Unbuffered code must contain valid C# statements only."));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Peek(0), Is.EqualTo('-'));
        }

        [TestCase("-\n", 2, 1)]
        [TestCase("-\n  \n", 3, 1)]
        [TestCase("-\n  \n  \n", 4, 1)]
        [TestCase("-\ntext", 1, 2)]
        public static void TryTokenize_ShouldThrowWhenDashBlockHasNoCode(string input, int expectedLine, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>(() => TryTokenize<UnbufferedCodeToken>(new LexerState(source)))!;
            Assert.That(error.Diagnostics[0].Message, Is.EqualTo("Unbuffered code must contain valid C# statements only."));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Peek(0), Is.EqualTo('-'));
        }

        [TestCase("")]
        [TestCase("=")]
        [TestCase("!= html")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonUnbufferedCodeToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<UnbufferedCodeToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
