/********************************************************************************
* TokenTests.RenderedExpression.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class RenderedExpressionTokenTests
    {
        [TestCase("= title", "title", true)]
        [TestCase("!= html", "html", false)]
        [TestCase("=   title", "title", true)]
        [TestCase("!=\thtml", "html", false)]
        public static void TryTokenize_ShouldReturnRenderedExpressionToken(string input, string value, bool mustEscape)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(RenderedExpressionToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new RenderedExpressionToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = value,
                    MustEscape = mustEscape
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string code = "title";
            string input = "= " + code + lineBreak + "p= title";
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(RenderedExpressionToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new RenderedExpressionToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, code.Length + 3),
                    Value = code,
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, code.Length + 3)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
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

            TokenTest.AssertRejects(RenderedExpressionToken.TryTokenize(new LexerState(source)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
