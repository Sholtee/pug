/********************************************************************************
* TokenTests.EndAttributes.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class EndAttributesTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnEndAttributesToken()
        {
            using SourceReader source = new(new StringReader(") text"));

            Token token = AssertTokenizes<EndAttributesToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new EndAttributesToken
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

        [Test]
        public static void TryTokenize_ShouldSkipLeadingWhitespace()
        {
            using SourceReader source = new(new StringReader(" \t\r\n  )text"));

            Token token = AssertTokenizes<EndAttributesToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new EndAttributesToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 3),
                        new SourceLocation(2, 4)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 4)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase("  text")]
        public static void TryTokenize_ShouldRejectNonEndAttributesToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EndAttributesToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
