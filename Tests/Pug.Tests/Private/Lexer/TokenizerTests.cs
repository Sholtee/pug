/********************************************************************************
* TokenizerTests.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class TokenizerTests
    {
        [Test]
        public static void TryTokenize_ShouldThrowWhenCurrentModeRejectsInput()
        {
            SourceReader source = new(new StringReader(")"));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => Tokenizer.TryTokenize(source, LexerMode.Attributes).ToArray()
            )!;
            Assert.That(error.Message, Does.Contain(nameof(AttributeToken)));
            Assert.That(error.Message, Does.Contain(nameof(EndAttributesToken)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowWithDefaultAndStatementExpectedTokensWhenDefaultRejectsInput()
        {
            SourceReader source = new(new StringReader("?"));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => Tokenizer.TryTokenize(source).ToArray()
            )!;
            Assert.That(error.Message, Does.Contain(nameof(IndentToken)));
            Assert.That(error.Message, Does.Contain(nameof(NewlineToken)));
            Assert.That(error.Message, Does.Contain(nameof(OutdentToken)));
            Assert.That(error.Message, Does.Contain(nameof(BlockToken)));
            Assert.That(error.Message, Does.Contain(nameof(YieldToken)));
            Assert.That(error.Message, Does.Not.Contain(nameof(LayoutToken)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, 1).ToString(), Is.EqualTo("?"));
        }

        [Test]
        public static void TryTokenize_ShouldDistinguishBareDashBlockCodeFromInlineDashCode()
        {
            // BlockCodeToken and CodeStatementToken both start with '-'; registration order keeps bare '-' distinct from '- ...'.
            AssertTokenize(
                "-\n",
                new BlockCodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 2)
                },
                new Location(1, 2));
            AssertTokenize(
                "- var x = 10",
                new CodeStatementToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 13),
                    Value = "var x = 10"
                },
                new Location(1, 13));
            AssertTokenize(
                "= title",
                new CodeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 8),
                    Value = "title",
                    MustEscape = true
                },
                new Location(1, 8));

            static void AssertTokenize(string input, Token expectedToken, Location expectedLocation)
            {
                SourceReader source = new(new StringReader(input));

                Token token = Tokenizer.TryTokenize(source, LexerMode.Statement).First();

                Assert.That(token, Is.EqualTo(expectedToken));
                Assert.That(source.Location, Is.EqualTo(expectedLocation));
            }
        }

        [Test]
        public static void TryTokenize_ShouldCommit()
        {
            SourceReader source = new(new StringReader(":  strong"));

            Token token = Tokenizer.TryTokenize(source, LexerMode.Tag).First();

            Assert.That(
                token,
                Is.EqualTo(new ColonToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, 4)
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 4)));
        }

        [Test]
        public static void TryTokenize_ShouldReturnToDefaultModeAfterDotToken()
        {
            SourceReader source = new(new StringReader("div.\n  kutya\n    cica\np"));

            Token[] tokens = Tokenizer.TryTokenize(source).ToArray();

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new TagToken
                    {
                        Start = new Location(1, 1),
                        End = new Location(1, 4),
                        Value = "div"
                    },
                    new DotToken
                    {
                        Start = new Location(1, 4),
                        End = new Location(1, 5)
                    },
                    new TextToken
                    {
                        Start = new Location(2, 3),
                        End = new Location(2, 8),
                        Value = "kutya"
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
                        End = new Location(3, 9),
                        Value = "  cica"
                    },
                    new NewlineToken
                    {
                        Start = new Location(4, 1),
                        End = new Location(4, 1)
                    },
                    new TagToken
                    {
                        Start = new Location(4, 1),
                        End = new Location(4, 2),
                        Value = "p"
                    }
                }));
        }
    }
}
