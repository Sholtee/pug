/********************************************************************************
* TokenTests.PipelessText.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class PipelessTextTokenTests
    {
        private static LexerState CreateState(SourceReader source, int parentIndent = 0)
        {
            LexerState state = new(source);

            if (parentIndent > 0)
                state.Indentation.PushIndent(parentIndent);

            Assert.That(TokenTest.AssertTokenizesMany(StartPipelessTextToken.TryTokenize, state), Is.Empty);

            return state;
        }

        [Test]
        public static void TryTokenize_ShouldReturnMultilineTextAndLeaveDedentingLineBreak()
        {
            SourceReader source = new(new StringReader("\n  first\n    second\n  third\np"));
            LexerState state = CreateState(source);

            Token token = TokenTest.AssertTokenizes(PipelessTextToken.TryTokenize, state);

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    Start = new SourceLocation(2, 1),
                    End = new SourceLocation(4, 8),
                    Value = "  first\n    second\n  third"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(4, 8)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldStripHolderIndent()
        {
            SourceReader source = new(new StringReader("\n    first\n      second\n  sibling"));

            Token token = TokenTest.AssertTokenizes(PipelessTextToken.TryTokenize, CreateState(source, 2));

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    Start = new SourceLocation(2, 3),
                    End = new SourceLocation(3, 13),
                    Value = "  first\n    second"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 13)));
            Assert.That(source.Read(0, 10).ToString(), Is.EqualTo("\n  sibling"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveBlankLines()
        {
            SourceReader source = new(new StringReader("\n  first\n\n  third\np"));

            Token token = TokenTest.AssertTokenizes(PipelessTextToken.TryTokenize, CreateState(source));

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    Start = new SourceLocation(2, 1),
                    End = new SourceLocation(4, 8),
                    Value = "  first\n\n  third"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(4, 8)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveLeadingBlankLineAfterStart()
        {
            SourceReader source = new(new StringReader("\n\n  text"));

            Token token = TokenTest.AssertTokenizes(PipelessTextToken.TryTokenize, CreateState(source));

            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new PipelessTextToken
                    {
                        Start = new SourceLocation(2, 1),
                        End = new SourceLocation(3, 7),
                        Value = "\n  text"
                    }
                )
            );
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeTextInterpolation()
        {
            SourceReader source = new(new StringReader("\n  Hello #{name}"));
            LexerState state = CreateState(source);

            Token token = TokenTest.AssertTokenizes(PipelessTextToken.TryTokenize, state);

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    Start = new SourceLocation(2, 1),
                    End = new SourceLocation(2, 9),
                    Value = "  Hello "
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 9)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("#{name}"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveIndentBeforeTextInterpolation()
        {
            SourceReader source = new(new StringReader("\n  #{name}"));

            Token[] tokens = TokenTest.AssertTokenizesMany(PipelessTextToken.TryTokenize, CreateState(source));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipelessTextToken
                    {
                        Start = new SourceLocation(2, 1),
                        End = new SourceLocation(2, 3),
                        Value = "  "
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("#{name}"));
        }

        [Test]
        public static void TryTokenize_ShouldAcceptCrLfAndTrailingEndOfSource()
        {
            SourceReader source = new(new StringReader("\r\n  text"));

            Token token = TokenTest.AssertTokenizes(PipelessTextToken.TryTokenize, CreateState(source));

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    Start = new SourceLocation(2, 1),
                    End = new SourceLocation(2, 7),
                    Value = "  text"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void StartTryTokenize_ShouldRejectEmptyBlock()
        {
            SourceReader source = new(new StringReader("\np"));
            LexerState state = new(source);

            TokenTest.AssertRejects(StartPipelessTextToken.TryTokenize, state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void StartTryTokenize_ShouldReturnEmptySuccessAfterConsumingOpeningLineBreak()
        {
            SourceReader source = new(new StringReader("\n"));
            LexerState state = new(source);

            Assert.That(TokenTest.AssertTokenizesMany(StartPipelessTextToken.TryTokenize, state), Is.Empty);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void StartTryTokenize_ShouldStripParentIndent()
        {
            SourceReader source = new(new StringReader("\n    text"));
            LexerState state = new(source);
            state.Indentation.PushIndent(2);

            Assert.That(TokenTest.AssertTokenizesMany(StartPipelessTextToken.TryTokenize, state), Is.Empty);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo("  text"));
        }

        [Test]
        public static void StartTryTokenize_ShouldEstablishIndentationCharacter()
        {
            SourceReader source = new(new StringReader("\n\ttext"));
            LexerState state = new(source);

            Assert.That(TokenTest.AssertTokenizesMany(StartPipelessTextToken.TryTokenize, state), Is.Empty);

            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo('\t'));
        }

        [Test]
        public static void TryTokenize_ShouldEstablishIndentationCharacterAfterLeadingBlankLine()
        {
            SourceReader source = new(new StringReader("\n\n\ttext"));
            LexerState state = CreateState(source);

            TokenTest.AssertTokenizes(PipelessTextToken.TryTokenize, state);

            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo('\t'));
        }

        [Test]
        public static void TryTokenize_ShouldRejectDedentAfterInterpolation()
        {
            SourceReader source = new(new StringReader("\np"));
            LexerState state = new(source);

            TokenTest.AssertRejects(PipelessTextToken.TryTokenize, state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldRejectTextInterpolationWithoutConsumingIt()
        {
            SourceReader source = new(new StringReader("#{name}"));
            LexerState state = new(source);

            TokenTest.AssertRejects(PipelessTextToken.TryTokenize, state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("#{name}"));
        }

        [Test]
        public static void TryTokenize_ShouldRejectEndOfSource()
        {
            SourceReader source = new(new StringReader(string.Empty));
            LexerState state = new(source);

            TokenTest.AssertRejects(PipelessTextToken.TryTokenize, state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
