/********************************************************************************
* TokenTests.Pipe.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class PipeTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldExcludeSeparatorFromSpan()
        {
            using SourceReader source = new(new StringReader("| text"));

            Token token = AssertTokenizes<PipeToken>(CreateStateFor(source));

            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new PipeToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 2)
                        )
                    }
                )
            );
        }

        [TestCase("")]
        [TestCase("Hello")]
        [TestCase(" Hello")]
        [TestCase("\tHello")]
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldConsumeOneSeparator(string remaining)
        {
            using SourceReader source = new(new StringReader("| " + remaining));

            AssertTokenizes<PipeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 3)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("")]
        [TestCase("Hello")]
        [TestCase("\tHello")]
        [TestCase("\n")]
        [TestCase("\r\n")]
        [TestCase("|")]
        public static void TryTokenize_ShouldPreserveNonSpaceSuffix(string remaining)
        {
            using SourceReader source = new(new StringReader("|" + remaining));

            AssertTokenizes<PipeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase(" |")]
        [TestCase("\t|")]
        public static void TryTokenize_ShouldRejectNonPipe(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<PipeToken>(CreateStateFor(source));
        }
    }
}
