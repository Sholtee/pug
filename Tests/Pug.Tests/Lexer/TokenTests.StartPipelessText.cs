/********************************************************************************
* TokenTests.StartPipelessText.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class StartPipelessTextTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldRejectWhenInputDoesNotStartWithLineBreak()
        {
            using SourceReader source = new(new StringReader("text"));
            LexerState state = CreateStateFor(source);

            AssertRejects<StartPipelessTextToken>(state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldRejectEmptyBlock()
        {
            using SourceReader source = new(new StringReader("\np"));
            LexerState state = CreateStateFor(source);

            AssertRejects<StartPipelessTextToken>(state);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("\np"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnTokenAfterConsumingOpeningLineBreak()
        {
            using SourceReader source = new(new StringReader("\n"));
            LexerState state = CreateStateFor(source);

            Assert.That
            (
                AssertTokenizes<StartPipelessTextToken>(state),
                Is.EqualTo(new StartPipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(2, 1)
                    )
                })
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStripParentIndent()
        {
            using SourceReader source = new(new StringReader("\n    text"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);

            Assert.That
            (
                AssertTokenizes<StartPipelessTextToken>(state),
                Is.EqualTo(new StartPipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(2, 3)
                    )
                })
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo("  text"));
        }

        [Test]
        public static void TryTokenize_ShouldNotEstablishIndentationCharacter()
        {
            using SourceReader source = new(new StringReader("\n\ttext"));
            LexerState state = CreateStateFor(source);

            Assert.That(AssertTokenizes<StartPipelessTextToken>(state), Is.TypeOf<StartPipelessTextToken>());

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }
    }
}
