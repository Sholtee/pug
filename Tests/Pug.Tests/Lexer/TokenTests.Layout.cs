/********************************************************************************
* TokenTests.Layout.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Text;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Pug.Properties;

    [TestFixture]
    internal sealed class LayoutTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldRejectWhenInputDoesNotStartWithLineBreak()
        {
            SourceReader source = new(new StringReader("  span"));

            TokenTest.AssertRejects(LayoutToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("  "));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldReturnNewlineTokenForSameIndentation_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnNewlineTokenForSameIndentation_WithCrLf")]
        public static void TryTokenize_ShouldReturnNewlineTokenForSameIndentation(string lineBreak)
        {
            SourceReader source = new(new StringReader($"{lineBreak}span"));

            Token token = TokenTest.AssertTokenizes(NewlineToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new NewlineToken
                {
                    Start = new SourceLocation(2, 1),
                    End = new SourceLocation(2, 1)
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnNewlineTokenForBlankLine()
        {
            SourceReader source = new(new StringReader("\n\nspan"));

            Token token = TokenTest.AssertTokenizes(NewlineToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new NewlineToken
                {
                    Start = new SourceLocation(2, 1),
                    End = new SourceLocation(2, 1)
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(source.Peek(0), Is.EqualTo('\n'));
        }

        [Test]
        public static void TryTokenize_ShouldReturnIndentTokenForGreaterIndentation()
        {
            SourceReader source = new(new StringReader("\n  span"));

            Token token = TokenTest.AssertTokenizes(LayoutToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new IndentToken
                {
                    Start = new SourceLocation(2, 1),
                    End = new SourceLocation(2, 3),
                    Value = 2
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnOutdentTokenForPreviousIndentation()
        {
            SourceReader source = new(new StringReader("\n  span"));
            LexerState state = new(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            Token[] tokens = TokenTest.AssertTokenizesMany(LayoutToken.TryTokenize, state);

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new OutdentToken
                    {
                        Start = new SourceLocation(2, 4),
                        End = new SourceLocation(2, 5)
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnMultipleOutdentTokensForMultipleClosedIndentations()
        {
            SourceReader source = new(new StringReader("\nspan"));
            LexerState state = new(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);

            Token[] tokens = TokenTest.AssertTokenizesMany(LayoutToken.TryTokenize, state);

            // Each outdent marks one indentation column being closed.
            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new OutdentToken
                    {
                        Start = new SourceLocation(2, 4),
                        End = new SourceLocation(2, 5)
                    },
                    new OutdentToken
                    {
                        Start = new SourceLocation(2, 2),
                        End = new SourceLocation(2, 3)
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForInconsistentIndentation()
        {
            SourceReader source = new(new StringReader("\n  span"));
            LexerState state = new(source);
            state.Indentation.PushIndent(4);

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.AssertTokenizesMany(LayoutToken.TryTokenize, state)
            )!;

            Assert.That
            (
                error.Message,
                Is.EqualTo(string.Format(Resources.Culture, Resources.IndentToken_InconsistentIndentation, 0, 4))
            );
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 3)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForMixedIndentationCharacters()
        {
            SourceReader source = new(new StringReader("\n \tspan"));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(LayoutToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 2)));
        }
    }
}
