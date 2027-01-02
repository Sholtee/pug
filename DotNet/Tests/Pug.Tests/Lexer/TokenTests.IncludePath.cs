/********************************************************************************
* TokenTests.IncludePath.cs                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class IncludePathTokenTests : TokenTest
    {
        [TestCase(" article.md", 2, "article.md")]
        [TestCase("  includes/article.md  ", 3, "includes/article.md")]
        [TestCase("\tincludes/article.md\t", 2, "includes/article.md")]
        [TestCase(" \tincludes/my article.md \t", 3, "includes/my article.md")]
        public static void TryTokenize_ShouldReturnIncludePathToken(string input, int expectedStartColumn, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IncludePathToken>(CreateStateFor(source));
            IncludePathToken expectedToken = new()
            {
                SourceSpan = new SourceSpan
                (
                    null,
                    new SourceLocation(1, expectedStartColumn),
                    new SourceLocation(1, input.Length + 1)
                ),
                Value = value
            };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(expectedToken));
                    Assert.That(source.Location, Is.EqualTo(expectedToken.SourceSpan.End));
                }
            );
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCr")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_includePath = " article.md";
            string input = c_includePath + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IncludePathToken>(CreateStateFor(source));
            IncludePathToken expectedToken = new()
            {
                SourceSpan = new SourceSpan
                (
                    null,
                    new SourceLocation(1, 2),
                    new SourceLocation(1, c_includePath.Length + 1)
                ),
                Value = "article.md"
            };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(expectedToken));
                    Assert.That(source.Location, Is.EqualTo(expectedToken.SourceSpan.End));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("")]
        [TestCase("article.md")]
        [TestCase("\narticle.md")]
        [TestCase("\rarticle.md")]
        [TestCase("\r\narticle.md")]
        public static void TryTokenize_ShouldRequireInlineWhitespace(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IncludePathToken>(CreateStateFor(source));
        }

        [TestCase(" ")]
        [TestCase("  ")]
        [TestCase("\t")]
        [TestCase(" \t")]
        [TestCase(" \n")]
        [TestCase(" \r")]
        [TestCase(" \r\n")]
        [TestCase(" \np Next")]
        public static void TryTokenize_ShouldRejectEmptyPath(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IncludePathToken>(CreateStateFor(source));
        }
    }
}
