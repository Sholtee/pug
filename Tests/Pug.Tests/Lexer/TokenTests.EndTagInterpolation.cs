/********************************************************************************
* TokenTests.EndTagInterpolation.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class EndTagInterpolationTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnEndTagInterpolationToken()
        {
            using SourceReader source = new(new StringReader("] text"));

            Token token = AssertTokenizes<EndTagInterpolationToken>(new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(new EndTagInterpolationToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 2)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [TestCase("")]
        [TestCase("[")]
        [TestCase(" ]")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonEndTagInterpolationToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EndTagInterpolationToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
