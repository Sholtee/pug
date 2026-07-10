/********************************************************************************
* TokenTests.Pipe.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class PipeTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldReturnPipeAndTextTokens()
        {
            SourceReader source = new(new StringReader("| Hello #{name}!"));

            Token[] tokens = TokenTest.AssertTokenizesMany(PipeToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipeToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(1, 3),
                        End = new Location(1, 9),
                        Value = "Hello "
                    },
                    new TextInterpolationToken
                    {
                        Start = new Location(1, 9),
                        End = new Location(1, 16),
                        Value = "name",
                        MustEscape = true
                    },
                    new TextToken
                    {
                        Start = new Location(1, 16),
                        End = new Location(1, 17),
                        Value = "!"
                    }
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldAllowInterpolationWithoutTextBeforeIt()
        {
            SourceReader source = new(new StringReader("| #{name}"));

            Token[] tokens = TokenTest.AssertTokenizesMany(PipeToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipeToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextInterpolationToken
                    {
                        Start = new Location(1, 3),
                        End = new Location(1, 10),
                        Value = "name",
                        MustEscape = true
                    }
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForInvalidTextInterpolationExpression()
        {
            SourceReader source = new(new StringReader("| text #{name"));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => PipeToken.TryTokenize(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.Interpolation_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 8)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo("#{name"));
        }

        [Test]
        public static void TryTokenize_ShouldAllowTextWithoutSeparatorAfterPipe()
        {
            SourceReader source = new(new StringReader("|Hello"));

            Token[] tokens = TokenTest.AssertTokenizesMany(PipeToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipeToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(1, 2),
                        End = new Location(1, 7),
                        Value = "Hello"
                    }
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReturnOnlyPipeTokenWhenPipeLineHasNoText()
        {
            SourceReader source = new(new StringReader("|\n"));

            Token[] tokens = TokenTest.AssertTokenizesMany(PipeToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipeToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 2)));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase(" text")]
        public static void TryTokenize_ShouldRejectNonPipeToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(PipeToken.TryTokenize(new LexerState(source)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
