/********************************************************************************
* TokenTests.StartText.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class StartTextTokenTests : TokenTest
    {
        [TestCase(" ")]
        [TestCase(" Hello")]
        [TestCase("  Hello")]
        [TestCase("\t")]
        [TestCase("\t\tHello")]
        public static void TryTokenize_ShouldConsumeOneSeparator(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<StartTextToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new StartTextToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 2)
                            )
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
                }
            );
        }

        [TestCase("")]
        [TestCase("\r")]
        [TestCase("\n")]
        [TestCase("\u00a0")]
        [TestCase("Hello")]
        [TestCase("#{name}")]
        public static void TryTokenize_ShouldRejectNonSeparatorPrefix(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<StartTextToken>(CreateStateFor(source));
        }
    }
}
