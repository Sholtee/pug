/********************************************************************************
* TokenTests.Indent.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class IndentTokenTests : TokenTest
    {
        [TestCase(2)]
        [TestCase(1)]
        [TestCase(0)]
        public static void TryTokenize_ShouldRejectNonIncreasingIndentation(int indents)
        {
            using SourceReader source = new(new StringReader($"\n{new string(' ', indents)}span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.IndentCharacter = ' ';
            state.Indentation.PushIndent(2);

            TokenizationResult result = IndentToken.TryTokenize(state, new LineIndentation(1, indents, ' '), out IndentToken token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.NoMatch));
                    Assert.That(token, Is.Null);
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(state.Indentation.NextIndent, Is.Zero);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase(' ')]
        [TestCase('\t')]
        public static void TryTokenize_ShouldCreateIndent(char indentCharacter)
        {
            using SourceReader source = new(new StringReader($"\n{new string(indentCharacter, 2)}span"));
            LexerState state = CreateStateFor(source);

            Token token = AssertTokenizes<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new IndentToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(2, 1),
                                new SourceLocation(2, 3)
                            ),
                            Width = 2
                        })
                    );
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(indentCharacter));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(state.Indentation.NextIndent, Is.Zero);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldPushNestedIndent()
        {
            using SourceReader source = new(new StringReader("\n    span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.IndentCharacter = ' ';
            state.Indentation.PushIndent(2);

            IndentToken token = (IndentToken) AssertTokenizes<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Width, Is.EqualTo(4));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(4));
                    Assert.That(state.Indentation.NextIndent, Is.EqualTo(2));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldApplyOffsetToTokenWidth()
        {
            using SourceReader source = new(new StringReader("\n  span"));
            LexerState state = new
            (
                source,
                new DiagnosticBag(),
                new StringBuilderPool(),
                indentationOffset: 4
            );

            IndentToken token = (IndentToken) AssertTokenizes<LayoutToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Width, Is.EqualTo(6));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(2, 1), new SourceLocation(2, 3))));
                }
            );
        }

        // Indentation is handled by TokenWriter rather than emitted by the token.
        [Test]
        public static void WriteTo_ShouldLeaveOutputUnchanged()
        {
            Mock<ITextOutput> output = new(MockBehavior.Strict);
            IndentToken token = new() { SourceSpan = default, Width = 2 };

            token.WriteTo(output.Object);

            output.VerifyNoOtherCalls();
        }
    }
}
