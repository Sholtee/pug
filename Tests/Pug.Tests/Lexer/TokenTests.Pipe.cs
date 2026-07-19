/********************************************************************************
* TokenTests.Pipe.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class PipeTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldReturnPipeTokenAndConsumeSeparator()
        {
            SourceReader source = new(new StringReader("| Hello #{name}!"));

            Token token = TokenTest.AssertTokenizes(PipeToken.TryTokenize, new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(
                    new PipeToken
                    {
                        Start = new SourceLocation(1, 1),
                        End = new SourceLocation(1, 2)
                    }
                ));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 3)));
            Assert.That(source.Read(0, 14).ToString(), Is.EqualTo("Hello #{name}!"));
        }

        [Test]
        public static void TryTokenize_ShouldAllowTextWithoutSeparatorAfterPipe()
        {
            SourceReader source = new(new StringReader("|Hello"));

            Token token = TokenTest.AssertTokenizes(PipeToken.TryTokenize, new LexerState(source));

            Assert.That(
                token,
                Is.EqualTo(
                    new PipeToken
                    {
                        Start = new SourceLocation(1, 1),
                        End = new SourceLocation(1, 2)
                    }
                ));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo("Hello"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnOnlyPipeTokenWhenPipeLineHasNoText()
        {
            SourceReader source = new(new StringReader("|\n"));

            Token[] tokens = TokenTest.AssertTokenizesMany(PipeToken.TryTokenize, new LexerState(source));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipeToken
                    {
                        Start = new SourceLocation(1, 1),
                        End = new SourceLocation(1, 2)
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
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(PipeToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
