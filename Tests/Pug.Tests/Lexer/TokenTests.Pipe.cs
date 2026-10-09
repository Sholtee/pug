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
        public static void TryTokenize_ShouldReturnPipeTokenAndConsumeSeparator()
        {
            using SourceReader source = new(new StringReader("| Hello #{name}!"));

            Token token = AssertTokenizes<PipeToken>(CreateStateFor(source));

            Assert.That(
                token,
                Is.EqualTo(
                    new PipeToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 2)
                        )
                    }
                ));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 3)));
            Assert.That(source.Read(0, 14).ToString(), Is.EqualTo("Hello #{name}!"));
        }

        [Test]
        public static void TryTokenize_ShouldAllowTextWithoutSeparatorAfterPipe()
        {
            using SourceReader source = new(new StringReader("|Hello"));

            Token token = AssertTokenizes<PipeToken>(CreateStateFor(source));

            Assert.That(
                token,
                Is.EqualTo(
                    new PipeToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 2)
                        )
                    }
                ));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo("Hello"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnOnlyPipeTokenWhenPipeLineHasNoText()
        {
            using SourceReader source = new(new StringReader("|\n"));

            Token[] tokens = AssertTokenizesMany<PipeToken>(CreateStateFor(source));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipeToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 2)
                        )
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase(" text")]
        public static void TryTokenize_ShouldRejectNonPipeToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<PipeToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
