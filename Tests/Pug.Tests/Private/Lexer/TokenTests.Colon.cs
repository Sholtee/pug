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

            Assert.That(ColonToken.TryTokenize(source, out Token? token), Is.True);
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

            Assert.That(ColonToken.TryTokenize(source, out Token? token), Is.False);
            Assert.That(token, Is.Null);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
