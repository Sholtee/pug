/********************************************************************************
* TokenTests.PipelessText.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class PipelessTextTokenTests : TokenTest
    {
        private static LexerState CreateState(SourceReader source, int parentIndent = 0)
        {
            LexerState state = CreateStateFor(source);

            if (parentIndent > 0)
                state.Indentation.PushIndent(parentIndent);

            Assert.That(AssertTokenizes<StartPipelessTextToken>(state), Is.TypeOf<StartPipelessTextToken>());

            return state;
        }

        [Test]
        public static void TryTokenize_ShouldReturnMultilineTextAndLeaveDedentingLineBreak()
        {
            using SourceReader source = new(new StringReader("\n  first\n    second\n  third\np"));
            LexerState state = CreateState(source);

            Token token = AssertTokenizes<PipelessTextToken>(state);

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(4, 8)
                    ),
                    Value = "  first\n    second\n  third"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(4, 8)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldStripHolderIndent()
        {
            using SourceReader source = new(new StringReader("\n    first\n      second\n  sibling"));

            Token token = AssertTokenizes<PipelessTextToken>(CreateState(source, 2));

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 3),
                        new SourceLocation(3, 13)
                    ),
                    Value = "  first\n    second"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 13)));
            Assert.That(source.Read(0, 10).ToString(), Is.EqualTo("\n  sibling"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveBlankLines()
        {
            using SourceReader source = new(new StringReader("\n  first\n\n  third\np"));

            Token token = AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(4, 8)
                    ),
                    Value = "  first\n\n  third"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(4, 8)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveLeadingBlankLineAfterStart()
        {
            using SourceReader source = new(new StringReader("\n\n  text"));

            Token token = AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new PipelessTextToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(2, 1),
                            new SourceLocation(3, 7)
                        ),
                        Value = "\n  text"
                    }
                )
            );
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeTextInterpolation()
        {
            using SourceReader source = new(new StringReader("\n  Hello #{name}"));
            LexerState state = CreateState(source);

            Token token = AssertTokenizes<PipelessTextToken>(state);

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(2, 9)
                    ),
                    Value = "  Hello "
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 9)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("#{name}"));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeTagInterpolation()
        {
            using SourceReader source = new(new StringReader("\n  Hello #[strong name]"));
            LexerState state = CreateState(source);

            Token token = AssertTokenizes<PipelessTextToken>(state);

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(2, 9)
                    ),
                    Value = "  Hello "
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 9)));
            Assert.That(source.Read(0, 14).ToString(), Is.EqualTo("#[strong name]"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveIndentBeforeTextInterpolation()
        {
            using SourceReader source = new(new StringReader("\n  #{name}"));

            Token[] tokens = AssertTokenizesMany<PipelessTextToken>(CreateState(source));

            Assert.That(
                tokens,
                Is.EqualTo(new Token[]
                {
                    new PipelessTextToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(2, 1),
                            new SourceLocation(2, 3)
                        ),
                        Value = "  "
                    }
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(source.Read(0, 7).ToString(), Is.EqualTo("#{name}"));
        }

        [Test]
        public static void TryTokenize_ShouldAcceptCrLfAndTrailingEndOfSource()
        {
            using SourceReader source = new(new StringReader("\r\n  text"));

            Token token = AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.That(
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(2, 7)
                    ),
                    Value = "  text"
                }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldNotEstablishIndentationCharacterAfterLeadingBlankLine()
        {
            using SourceReader source = new(new StringReader("\n\n\ttext"));
            LexerState state = CreateState(source);

            AssertTokenizes<PipelessTextToken>(state);

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }

        [Test]
        public static void TryTokenize_ShouldRejectDedentAfterInterpolation()
        {
            using SourceReader source = new(new StringReader("#{name}\np"));
            LexerState state = CreateStateFor(source);

            AssertTokenizes<TextInterpolationToken>(state);
            AssertRejects<PipelessTextToken>(state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 8)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [TestCase("#{name}")]
        [TestCase("#[strong name]")]
        public static void TryTokenize_ShouldRejectInterpolationWithoutConsumingIt(string input)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            AssertRejects<PipelessTextToken>(state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [Test]
        public static void TryTokenize_ShouldRejectEndOfSource()
        {
            using SourceReader source = new(new StringReader(string.Empty));
            LexerState state = CreateStateFor(source);

            AssertRejects<PipelessTextToken>(state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
