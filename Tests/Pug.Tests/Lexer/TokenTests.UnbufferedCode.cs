/********************************************************************************
* TokenTests.UnbufferedCode.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class UnbufferedCodeTokenTests
    {
        [TestCase("- var x = 10", "var x = 10")]
        [TestCase("-   var x = 10", "var x = 10")]
        [TestCase("-\tvar x = 10", "var x = 10")]
        [TestCase("- var x = 10 ", "var x = 10 ")]
        [TestCase("- var x = 10\t", "var x = 10\t")]
        public static void TryTokenize_ShouldReturnInlineUnbufferedCodeToken(string input, string value)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(UnbufferedCodeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new UnbufferedCodeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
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
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(UnbufferedCodeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new UnbufferedCodeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, expectedValue.Length + 3),
                    Value = expectedValue
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, expectedValue.Length + 3)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldReturnBlockUnbufferedCodeToken_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnBlockUnbufferedCodeToken_WithCrLf")]
        public static void TryTokenize_ShouldReturnBlockUnbufferedCodeToken(string lineBreak)
        {
            string input = "-" + lineBreak + "  var title = \"Pug\"" + lineBreak + "  Render(title)" + lineBreak + "p";
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(UnbufferedCodeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new UnbufferedCodeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(3, 16),
                    Value = "var title = \"Pug\"\nRender(title)"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 16)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [Test]
        public static void TryTokenizeBlock_ShouldEstablishIndentationCharacter()
        {
            SourceReader source = new(new StringReader("-\n\tRender()"));
            LexerState state = new(source);

            TokenTest.AssertTokenizes(UnbufferedCodeToken.TryTokenize, state);

            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo('\t'));
        }

        [Test]
        public static void TryTokenize_ShouldStripOpeningBlockIndentAndPreserveRelativeSpacing()
        {
            SourceReader source = new(new StringReader("-\n      if (enabled)\n        Render(title)\np"));

            Token token = TokenTest.AssertTokenizes(UnbufferedCodeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new UnbufferedCodeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(3, 22),
                    Value = "if (enabled)\n  Render(title)"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 22)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldThrowWhenDashHasNoCode()
        {
            SourceReader source = new(new StringReader("-"));

            LexerException error = Assert.Throws<LexerException>(() => TokenTest.TryTokenize(UnbufferedCodeToken.TryTokenize, new LexerState(source)))!;
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Peek(0), Is.EqualTo('-'));
        }

        [TestCase("- ", 1, 3)]
        [TestCase("-\t", 1, 3)]
        [TestCase("-\n", 2, 1)]
        [TestCase("-\n  \n", 3, 1)]
        [TestCase("-\n  \n  \n", 4, 1)]
        [TestCase("-\ntext", 1, 2)]
        public static void TryTokenize_ShouldThrowWhenDashBlockHasNoCode(string input, int expectedLine, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>(() => TokenTest.TryTokenize(UnbufferedCodeToken.TryTokenize, new LexerState(source)))!;
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Peek(0), Is.EqualTo('-'));
        }

        [TestCase("")]
        [TestCase("=")]
        [TestCase("!= html")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonUnbufferedCodeToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(UnbufferedCodeToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
