/********************************************************************************
* TokenTests.Layout.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Pug.Properties;

    [TestFixture]
    internal sealed class LayoutTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldRejectWhenInputDoesNotStartWithLineBreak()
        {
            SourceReader source = new(new StringReader("  span"));

            AssertRejects<LayoutToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("  "));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldReturnNewlineTokenForSameIndentation_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnNewlineTokenForSameIndentation_WithCrLf")]
        public static void TryTokenize_ShouldReturnNewlineTokenForSameIndentation(string lineBreak)
        {
            SourceReader source = new(new StringReader($"{lineBreak}span"));

            Token token = AssertTokenizes<NewlineToken>(new LexerState(source));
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

            Token token = AssertTokenizes<NewlineToken>(new LexerState(source));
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
        public static void TryTokenize_ShouldTreatTrailingWhitespaceAsBlankLine()
        {
            SourceReader source = new(new StringReader("\n  "));
            LexerState state = new(source);

            Token token = AssertTokenizes<NewlineToken>(state);

            Assert.That(
                token,
                Is.EqualTo(new NewlineToken
                {
                    Start = new SourceLocation(2, 1),
                    End = new SourceLocation(2, 1)
                }));
            Assert.That(state.Indentation.IndentCharacter, Is.Null);
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldNotEstablishIndentationFromBlankLine()
        {
            SourceReader source = new(new StringReader("\n\t\n  span"));
            LexerState state = new(source);

            AssertTokenizes<NewlineToken>(state);
            Token token = AssertTokenizes<LayoutToken>(state);

            Assert.That(token, Is.TypeOf<IndentToken>());
            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldNotValidateIndentationOnBlankLine()
        {
            SourceReader source = new(new StringReader("\n  span\n\t\n  sibling"));
            LexerState state = new(source);

            AssertTokenizes<LayoutToken>(state);
            source.Consume(4);
            AssertTokenizes<NewlineToken>(state);
            Token token = AssertTokenizes<NewlineToken>(state);

            Assert.That(token, Is.TypeOf<NewlineToken>());
            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("sibling"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnIndentTokenForGreaterIndentation()
        {
            SourceReader source = new(new StringReader("\n  span"));

            Token token = AssertTokenizes<LayoutToken>(new LexerState(source));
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

            Token[] tokens = AssertTokenizesMany<LayoutToken>(state);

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

            Token[] tokens = AssertTokenizesMany<LayoutToken>(state);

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
                () => AssertTokenizesMany<LayoutToken>(state)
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
                () => TryTokenize<LayoutToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 2)));
        }
    }
}
