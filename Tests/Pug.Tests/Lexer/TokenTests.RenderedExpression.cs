/********************************************************************************
* TokenTests.RenderedExpression.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class RenderedExpressionTokenTests
    {
        [TestCase("= title", "title", true)]
        [TestCase("!= html", "html", false)]
        [TestCase("=   title", "title", true)]
        [TestCase("!=\thtml", "html", false)]
        [TestCase("= title ", "title ", true)]
        [TestCase("!= html\t", "html\t", false)]
        public static void TryTokenize_ShouldReturnRenderedExpressionToken(string input, string value, bool mustEscape)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(RenderedExpressionToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new RenderedExpressionToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = value,
                    MustEscape = mustEscape
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        [TestCase(" \t", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndLf")]
        [TestCase(" \t", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string c_code = "title";
            string expectedValue = c_code + trailingWhitespace;
            string input = "= " + expectedValue + lineBreak + "p= title";
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(RenderedExpressionToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new RenderedExpressionToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, expectedValue.Length + 3),
                    Value = expectedValue,
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, expectedValue.Length + 3)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("= items[0", 10)]
        [TestCase("!= 'multiple characters'", 4)]
        [TestCase("= (items\n)", 9)]
        public static void TryTokenize_ShouldThrowForInvalidCSharpExpression(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(RenderedExpressionToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("=")]
        [TestCase("= ")]
        [TestCase("=\n")]
        [TestCase("!=")]
        [TestCase("!= ")]
        [TestCase("!")]
        [TestCase("! code")]
        [TestCase("- var x = 10")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonRenderedExpressionToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(RenderedExpressionToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
