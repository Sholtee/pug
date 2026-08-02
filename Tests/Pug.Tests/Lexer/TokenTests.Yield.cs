/********************************************************************************
* TokenTests.Yield.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class YieldTokenTests : TokenTest
    {
        [TestCase("yield")]
        [TestCase("yield ")]
        [TestCase("yield\t  ")]
        public static void TryTokenize_ShouldReturnYieldToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<YieldToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new YieldToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1)
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_statement = "yield  \t";
            using SourceReader source = new(new StringReader(c_statement + lineBreak + "p Content"));

            Token token = AssertTokenizes<YieldToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new YieldToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, c_statement.Length + 1)
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("yields")]
        [TestCase("YIELD")]
        [TestCase(" yield")]
        [TestCase("yield content")]
        public static void TryTokenize_ShouldRejectNonYieldToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<YieldToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
