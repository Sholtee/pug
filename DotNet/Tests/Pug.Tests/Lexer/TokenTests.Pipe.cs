/********************************************************************************
* TokenTests.Pipe.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class PipeTokenTests : TokenTest
    {
        [TestCase("| text")]
        [TestCase("|\ttext")]
        public static void TryTokenize_ShouldExcludeSeparatorFromSpan(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<PipeToken>(CreateStateFor(source));

            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new PipeToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 2)
                        )
                    }
                )
            );
        }

        [Test]
        [Combinatorial]
        public static void TryTokenize_ShouldConsumeOneSeparator([Values(" ", "\t")] string separator, [Values("", "Hello", " Hello", "\tHello", "\n", "\r\n")] string remaining)
        {
            using SourceReader source = new(new StringReader("|" + separator + remaining));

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
        [TestCase("\n")]
        [TestCase("\r\n")]
        [TestCase("|")]
        public static void TryTokenize_ShouldPreserveSuffixWithoutSeparator(string remaining)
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
