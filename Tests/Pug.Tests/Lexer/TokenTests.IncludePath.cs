/********************************************************************************
* TokenTests.IncludePath.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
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
        public static void TryTokenize_ShouldReturnIncludePathToken(string input, int expectedStartColumn, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IncludePathToken>(CreateStateFor(source));
            Assert.That
            (
                token,
                Is.EqualTo(new IncludePathToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, expectedStartColumn),
                        new SourceLocation(1, input.Length + 1)
                    ),
                    Value = value
                })
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_includePath = " article.md";
            string input = c_includePath + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IncludePathToken>(CreateStateFor(source));
            Assert.That
            (
                token,
                Is.EqualTo(new IncludePathToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 2),
                        new SourceLocation(1, c_includePath.Length + 1)
                    ),
                    Value = "article.md"
                })
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_includePath.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("article.md")]
        [TestCase("\narticle.md")]
        [TestCase("\r\narticle.md")]
        public static void TryTokenize_ShouldRejectInputWithoutLeadingWhitespace(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IncludePathToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase(" ")]
        [TestCase("  ")]
        [TestCase("\t")]
        [TestCase(" \t")]
        [TestCase(" \n")]
        [TestCase(" \r\n")]
        public static void TryTokenize_ShouldRejectEmptyPath(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IncludePathToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
