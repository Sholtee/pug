/********************************************************************************
* TokenTests.Colon.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class ColonTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldReturnColonToken()
        {
            SourceReader source = new(new StringReader(":  strong"));

            Token token = TokenTest.AssertTokenizes(ColonToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new ColonToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 4)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo("strong"));
        }

        [TestCase("")]
        [TestCase(":")]
        [TestCase(":strong")]
        [TestCase(":\tstrong")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonColonToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(ColonToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
