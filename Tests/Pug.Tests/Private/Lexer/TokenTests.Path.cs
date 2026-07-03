/********************************************************************************
* TokenTests.Path.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class PathTokenTests
    {
        [TestCase(" includes/nav.pug", "includes/nav.pug")]
        [TestCase("  includes/nav.pug  ", "includes/nav.pug")]
        [TestCase(" \tincludes/nav.pug\t", "includes/nav.pug")]
        public static void TryTokenize_ShouldReturnPathToken(string input, string value)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(PathToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new PathToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string path = "includes/nav.pug";
            string input = " " + path + lineBreak + "p Next";
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(PathToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new PathToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, path.Length + 2),
                    Value = path
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, path.Length + 2)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("includes/nav.pug")]
        [TestCase("\tincludes/nav.pug")]
        [TestCase(" ")]
        [TestCase("  ")]
        [TestCase(" \t")]
        [TestCase(" \n")]
        [TestCase(" \r\n")]
        public static void TryTokenize_ShouldRejectNonPathToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(PathToken.TryTokenize(new LexerState(source)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
