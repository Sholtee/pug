/********************************************************************************
* TokenTests.StartPipelessText.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class StartPipelessTextTokenTests : TokenTest
    {
        [TestCase("")]
        [TestCase("text")]
        [TestCase(" text")]
        [TestCase("\rtext")]
        public static void TryTokenize_ShouldRejectMissingLineBreak(string input)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            AssertRejects<StartPipelessTextToken>(state);
        }

        [TestCase("\np", 0)]
        [TestCase("\np", 2)]
        [TestCase("\n p", 2)]
        [TestCase("\n  p", 2)]
        public static void TryTokenize_ShouldRejectNonIncreasingIndentation(string input, int parentIndent)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(parentIndent);

            AssertRejects<StartPipelessTextToken>(state);
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldConsumeOpeningLineBreak(string lineBreak)
        {
            using SourceReader source = new(new StringReader(lineBreak));
            LexerState state = CreateStateFor(source);

            Token token = AssertTokenizes<StartPipelessTextToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), new SourceLocation(2, 1))));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [TestCase(' ')]
        [TestCase('\t')]
        public static void TryTokenize_ShouldStripParentIndent(char indentCharacter)
        {
            using SourceReader source = new(new StringReader($"\n{new string(indentCharacter, 4)}text"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);

            Token token = AssertTokenizes<StartPipelessTextToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), new SourceLocation(2, 3))));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(source.Read(0, 6).ToString(), Is.EqualTo($"{new string(indentCharacter, 2)}text"));
                }
            );
        }

        [TestCase("\n\n  text", 1, "\n  text")]
        [TestCase("\n \n  text", 2, "\n  text")]
        [TestCase("\n \t\n  text", 3, "\n  text")]
        [TestCase("\n    \n  text", 3, "  \n  text")]
        [TestCase("\n ", 2, "")]
        public static void TryTokenize_ShouldAcceptBlankOpeningLine(string input, int endColumn, string remaining)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);

            Token token = AssertTokenizes<StartPipelessTextToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), new SourceLocation(2, endColumn))));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, endColumn)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase(' ')]
        [TestCase('\t')]
        public static void TryTokenize_ShouldNotEstablishIndentationCharacter(char indentCharacter)
        {
            using SourceReader source = new(new StringReader($"\n{indentCharacter}text"));
            LexerState state = CreateStateFor(source);

            AssertTokenizes<StartPipelessTextToken>(state);

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }

        [TestCase("\n \ttext", null, 2)]
        [TestCase("\n\t text", null, 2)]
        [TestCase("\n\ttext", ' ', 1)]
        [TestCase("\n text", '\t', 1)]
        public static void TryTokenize_ShouldReportInvalidIndentation(string input, char? indentCharacter, int errorColumn)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);
            state.Indentation.IndentCharacter = indentCharacter;

            Diagnostic error = AssertReportsError<StartPipelessTextToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
                    Assert.That(error.Code, Is.EqualTo("PUG002"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, errorColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        // The marker changes TokenWriter state without writing visible text itself.
        [Test]
        public static void WriteTo_ShouldLeaveOutputUnchanged()
        {
            Mock<ITextOutput> output = new(MockBehavior.Strict);
            StartPipelessTextToken token = new() { SourceSpan = default };

            token.WriteTo(output.Object);

            output.VerifyNoOtherCalls();
        }
    }
}
