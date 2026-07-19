/********************************************************************************
* TokenTests.StartText.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class StartTextTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldConsumeOneLeadingSpaceWithoutReturningToken()
        {
            SourceReader source = new(new StringReader("  Hello"));

            Token[] tokens = TokenTest.AssertTokenizesMany(StartTextToken.TryTokenize, new LexerState(source));

            Assert.That(tokens, Is.Empty);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo(" Hello"));
        }

        [TestCase("")]
        [TestCase("\t")]
        [TestCase("\n")]
        [TestCase("Hello")]
        [TestCase("#{name}")]
        public static void TryTokenize_ShouldRejectInputWithoutLeadingSpace(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(StartTextToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
