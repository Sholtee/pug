/********************************************************************************
* TokenTests.MixinBlock.cs                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class MixinBlockTokenTests : TokenTest
    {
        [TestCase("block")]
        [TestCase("block ")]
        [TestCase("block\t  ")]
        public static void TryTokenize_ShouldReturnMixinBlockToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<MixinBlockToken>(CreateStateFor(source));
            SourceSpan expectedSpan = new(null, new SourceLocation(1, 1), new SourceLocation(1, input.Length + 1));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(new MixinBlockToken { SourceSpan = expectedSpan }));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [TestCase("block", "\n")]
        [TestCase("block", "\r\n")]
        [TestCase("block  \t", "\n")]
        [TestCase("block  \t", "\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string statement, string lineBreak)
        {
            using SourceReader source = new(new StringReader(statement + lineBreak + "p Content"));

            Token token = AssertTokenizes<MixinBlockToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("")]
        [TestCase("bloc")]
        [TestCase("blocks")]
        [TestCase("BLOCK")]
        [TestCase(" block")]
        public static void TryTokenize_ShouldRejectInvalidKeyword(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<MixinBlockToken>(CreateStateFor(source));
        }

        [TestCase("block content")]
        [TestCase("block\tcontent")]
        [TestCase("block:")]
        [TestCase("block\r")]
        public static void TryTokenize_ShouldRejectTrailingContent(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<MixinBlockToken>(CreateStateFor(source));
        }

        [Test]
        public static void WriteTo_ShouldWriteBlockKeyword()
        {
            Mock<ITextOutput> output = new(MockBehavior.Strict);
            output.Setup(static writer => writer.Write("block"));
            MixinBlockToken token = new() { SourceSpan = default };

            token.WriteTo(output.Object);

            output.Verify(static writer => writer.Write("block"), Times.Once);
            output.VerifyNoOtherCalls();
        }
    }
}
