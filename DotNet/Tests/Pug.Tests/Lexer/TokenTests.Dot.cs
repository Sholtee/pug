/********************************************************************************
* TokenTests.Dot.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class DotTokenTests : TokenTest
    {
        [TestCase("", "\n")]
        [TestCase("", "\r\n")]
        [TestCase(" ", "\n")]
        [TestCase("\t", "\n")]
        [TestCase(" \t", "\n")]
        [TestCase(" \t", "\r\n")]
        public static void TryTokenize_ShouldConsumeDotWithTrailingWhitespace(string whitespace, string lineBreak)
        {
            string remaining = lineBreak + "  text";
            using SourceReader source = new(new StringReader("." + whitespace + remaining));

            Token token = AssertTokenizes<DotToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new DotToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, whitespace.Length + 2)
                            )
                        })
                    );
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("")]
        [TestCase(".")]
        [TestCase(". \t")]
        [TestCase(".text")]
        [TestCase(". text\n")]
        [TestCase("..\n")]
        [TestCase(".\r")]
        [TestCase(".\v\n")]
        [TestCase(".\u00a0\n")]
        [TestCase(" .\n")]
        public static void TryTokenize_ShouldRejectNonDotToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<DotToken>(CreateStateFor(source));
        }
    }
}
