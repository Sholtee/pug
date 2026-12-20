/********************************************************************************
* TokenTests.Newline.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class NewlineTokenTests : TokenTest
    {
        [TestCase("\n", "")]
        [TestCase("\r\n", "")]
        [TestCase("\n", "  ")]
        [TestCase("\r\n", "  ")]
        [TestCase("\n", "\t")]
        [TestCase("\r\n", "\t")]
        public static void TryTokenize_ShouldMatchSameIndentation(string lineBreak, string indentation)
        {
            using SourceReader source = new(new StringReader($"{lineBreak}{indentation}span"));
            LexerState state = CreateStateFor(source);

            if (indentation.Length > 0)
            {
                state.Indentation.PushIndent(indentation.Length);
                state.Indentation.IndentCharacter = indentation[0];
            }

            Token token = AssertTokenizes<NewlineToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token.SourceSpan,
                        Is.EqualTo(new SourceSpan(null, new SourceLocation(2, 1), new SourceLocation(2, indentation.Length + 1)))
                    );
                    Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("span"));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldMatchOneBlankLine()
        {
            using SourceReader source = new(new StringReader("\n\nspan"));

            Token token = AssertTokenizes<NewlineToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(2, 1), new SourceLocation(2, 1))));
                    Assert.That(source.Peek(0), Is.EqualTo('\n'));
                }
            );
        }

        [TestCase("")]
        [TestCase("  ")]
        [TestCase("\t")]
        [TestCase(" \t")]
        public static void TryTokenize_ShouldMatchTrailingWhitespace(string whitespace)
        {
            using SourceReader source = new(new StringReader($"\n{whitespace}"));

            Token token = AssertTokenizes<NewlineToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(2, 1), new SourceLocation(2, 1))));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldNotSetIndentCharacterOnBlankLine()
        {
            using SourceReader source = new(new StringReader("\n\t\n"));
            LexerState state = CreateStateFor(source);

            AssertTokenizes<NewlineToken>(state);

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }

        [TestCase("\t")]
        [TestCase(" \t")]
        public static void TryTokenize_ShouldIgnoreBlankLineIndentation(string whitespace)
        {
            using SourceReader source = new(new StringReader($"\n{whitespace}\n"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.IndentCharacter = ' ';

            AssertTokenizes<NewlineToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(2));
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(' '));
                }
            );
        }

        [TestCase("")]
        [TestCase("span")]
        [TestCase("  span")]
        public static void TryTokenize_ShouldRejectMissingLineBreak(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<NewlineToken>(CreateStateFor(source));
        }

        [TestCase(0)]
        [TestCase(4)]
        public static void TryTokenize_ShouldRejectChangedIndentation(int currentIndent)
        {
            using SourceReader source = new(new StringReader("\n  span"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(currentIndent);
            state.Indentation.IndentCharacter = ' ';

            AssertRejects<NewlineToken>(state);
        }

        [Test]
        public static void TryTokenize_ShouldReportMixedIndentation()
        {
            using SourceReader source = new(new StringReader("\n \tspan"));

            AssertReportsError<NewlineToken>(CreateStateFor(source));
        }
    }
}
