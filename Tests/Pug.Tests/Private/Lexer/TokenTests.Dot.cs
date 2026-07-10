/********************************************************************************
* TokenTests.Dot.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class DotTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldReturnMultilineTextAndLeaveDedentingNewline()
        {
            SourceReader source = new(new StringReader(".\n  first\n    second\n  third\np"));

            Token[] tokens = TokenTest.AssertTokenizesMany(DotToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new DotToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 3),
                        End = new Location(2, 8),
                        Value = "first"
                    },
                    new TextToken
                    {
                        Start = new Location(2, 8),
                        End = new Location(3, 3),
                        Value = "\n"
                    },
                    new TextToken
                    {
                        Start = new Location(3, 3),
                        End = new Location(3, 11),
                        Value = "  second"
                    },
                    new TextToken
                    {
                        Start = new Location(3, 11),
                        End = new Location(4, 3),
                        Value = "\n"
                    },
                    new TextToken
                    {
                        Start = new Location(4, 3),
                        End = new Location(4, 8),
                        Value = "third"
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(4, 8)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldStripOpeningContentIndentAndPreserveRelativeTextSpacing()
        {
            SourceReader source = new(new StringReader(".\n      kutya\n        cica\np"));

            Token[] tokens = TokenTest.AssertTokenizesMany(DotToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new DotToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 7),
                        End = new Location(2, 12),
                        Value = "kutya"
                    },
                    new TextToken
                    {
                        Start = new Location(2, 12),
                        End = new Location(3, 7),
                        Value = "\n"
                    },
                    new TextToken
                    {
                        Start = new Location(3, 7),
                        End = new Location(3, 13),
                        Value = "  cica"
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(3, 13)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldUseOpeningContentLineAsBlockIndent()
        {
            SourceReader source = new(new StringReader(".\n    first\n  second\np"));

            Token[] tokens = TokenTest.AssertTokenizesMany(DotToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new DotToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 5),
                        End = new Location(2, 10),
                        Value = "first"
                    },
                    new TextToken
                    {
                        Start = new Location(2, 10),
                        End = new Location(3, 3),
                        Value = "\n"
                    },
                    new TextToken
                    {
                        Start = new Location(3, 3),
                        End = new Location(3, 9),
                        Value = "second"
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(3, 9)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnTextInterpolations()
        {
            SourceReader source = new(new StringReader(".\n  Hello #{name} and !{html}\np"));

            Token[] tokens = TokenTest.AssertTokenizesMany(DotToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new DotToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 3),
                        End = new Location(2, 9),
                        Value = "Hello "
                    },
                    new TextInterpolationToken
                    {
                        Start = new Location(2, 9),
                        End = new Location(2, 16),
                        Value = "name",
                        MustEscape = true
                    },
                    new TextToken
                    {
                        Start = new Location(2, 16),
                        End = new Location(2, 21),
                        Value = " and "
                    },
                    new TextInterpolationToken
                    {
                        Start = new Location(2, 21),
                        End = new Location(2, 28),
                        Value = "html",
                        MustEscape = false
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(2, 28)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveBlankLinesAsText()
        {
            SourceReader source = new(new StringReader(".\n  first\n\n  third\np"));

            Token[] tokens = TokenTest.AssertTokenizesMany(DotToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new DotToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 3),
                        End = new Location(2, 8),
                        Value = "first"
                    },
                    new TextToken
                    {
                        Start = new Location(2, 8),
                        End = new Location(3, 1),
                        Value = "\n"
                    },
                    new TextToken
                    {
                        Start = new Location(3, 1),
                        End = new Location(4, 3),
                        Value = "\n"
                    },
                    new TextToken
                    {
                        Start = new Location(4, 3),
                        End = new Location(4, 8),
                        Value = "third"
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(4, 8)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldAcceptTrailingWhitespaceAndCrLf()
        {
            SourceReader source = new(new StringReader(". \t\r\n  text"));

            Token[] tokens = TokenTest.AssertTokenizesMany(DotToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new DotToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 4)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 3),
                        End = new Location(2, 7),
                        Value = "text"
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(2, 7)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("")]
        [TestCase(".")]
        [TestCase(". ")]
        [TestCase(".text")]
        [TestCase(".\r")]
        [TestCase(" .\n")]
        public static void TryTokenize_ShouldRejectNonDotToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(DotToken.TryTokenize(new LexerState(source)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [Test]
        public static void TryTokenize_ShouldReturnParsedTextAndLeaveMalformedTextInterpolationUnread()
        {
            SourceReader source = new(new StringReader(".\n  text #{name"));

            Token[] tokens = TokenTest.AssertTokenizesMany(DotToken.TryTokenize(new LexerState(source)));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new DotToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 2)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 3),
                        End = new Location(2, 8),
                        Value = "text "
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(2, 8)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo("#{name"));
        }
    }
}
