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
    internal sealed class StartTextTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldConsumeOneLeadingSpaceWithoutReturningToken()
        {
            using SourceReader source = new(new StringReader("  Hello"));

            Token[] tokens = AssertTokenizesMany<StartTextToken>(new LexerState(source));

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
            using SourceReader source = new(new StringReader(input));

            AssertRejects<StartTextToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
