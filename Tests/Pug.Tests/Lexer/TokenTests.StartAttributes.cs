/********************************************************************************
* TokenTests.StartAttributes.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class StartAttributesTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnStartAttributesToken()
        {
            using SourceReader source = new(new StringReader("(href=\"/\")"));

            Token token = AssertTokenizes<StartAttributesToken>(CreateStateFor(source));

            Assert.That(
                token,
                Is.EqualTo(new StartAttributesToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, 2)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 9).ToString(), Is.EqualTo("href=\"/\")"));
        }

        [TestCase("")]
        [TestCase("href")]
        [TestCase(" href")]
        public static void TryTokenize_ShouldRejectNonStartAttributesToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<StartAttributesToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
