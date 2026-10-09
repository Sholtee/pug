/********************************************************************************
* TokenTests.Indent.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class IndentTokenTests : TokenTest
    {
        [TestCase(2, TestName = "TryTokenize_ShouldRejectSameIndentationWithoutChangingState")]
        [TestCase(1, TestName = "TryTokenize_ShouldRejectLowerIndentationWithoutChangingState")]
        public static void TryTokenize_ShouldRejectSameOrLowerIndentationWithoutChangingState(int indents)
        {
            using SourceReader source = new(new StringReader($"\n{new string(' ', indents)}span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.IndentCharacter = ' ';
            state.Indentation.PushIndent(2);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(IndentToken.TryTokenize(state, new LineIndentation(1, indents, ' '), out IndentToken token), Is.EqualTo(TokenizationResult.NoMatch));
                    Assert.That(token, Is.Null);
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(state.Indentation.NextIndent, Is.Zero);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(source.Read(0, indents + 5).ToString(), Is.EqualTo($"\n{new string(' ', indents)}span"));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReturnIndentTokenAndUpdateStateForGreaterIndentation()
        {
            using SourceReader source = new(new StringReader("\n  span"));
            LexerState state = CreateStateFor(source);

            Token token = AssertTokenizes<LayoutToken>(state);
            Assert.That(
                token,
                Is.EqualTo(new IndentToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(2, 3)
                    ),
                    Width = 2
                }));
            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
            Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
            Assert.That(state.Indentation.NextIndent, Is.Zero);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }

        [Test]
        public static void TryTokenize_ShouldPushIndentWithoutReplacingEstablishedCharacter()
        {
            using SourceReader source = new(new StringReader("\n    span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.IndentCharacter = ' ';
            state.Indentation.PushIndent(2);

            Token token = AssertTokenizes<LayoutToken>(state);

            Assert.That(
                token,
                Is.EqualTo(new IndentToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(2, 1),
                        new SourceLocation(2, 5)
                    ),
                    Width = 4
                }));
            Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
            Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(4));
            Assert.That(state.Indentation.NextIndent, Is.EqualTo(2));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 5)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
        }
    }
}
