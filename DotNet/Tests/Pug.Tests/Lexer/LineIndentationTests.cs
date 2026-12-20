/********************************************************************************
* LineIndentationTests.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Pug.Properties;

    [TestFixture]
    internal sealed class LineIndentationTests
    {
        [Test]
        public static void TryRead_ShouldRejectInputWithoutLineBreak()
        {
            using SourceReader source = new(new StringReader("  span"));
            LexerState state = new
            (
                source,
                new DiagnosticBag(),
                new StringBuilderPool()
            );
            state.Indentation.IndentCharacter = '\t';

            TokenizationResult result = LineIndentation.TryRead(state, out LineIndentation indentation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.NoMatch));
                    Assert.That(indentation, Is.EqualTo(default(LineIndentation)));
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo('\t'));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("\n", "  ", 1, ' ', TestName = "TryRead_ShouldReadSpaceIndentation_WithLf")]
        [TestCase("\r\n", "\t\t", 2, '\t', TestName = "TryRead_ShouldReadTabIndentation_WithCrLf")]
        public static void TryRead_ShouldReadIndentation(string lineBreak, string indents, int lineBreakLength, char indentCharacter)
        {
            using SourceReader source = new(new StringReader($"{lineBreak}{indents}span"));
            LexerState state = new
            (
                source,
                new DiagnosticBag(),
                new StringBuilderPool()
            );

            TokenizationResult result = LineIndentation.TryRead(state, out LineIndentation indentation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(indentation, Is.EqualTo(new LineIndentation(lineBreakLength, indents.Length, indentCharacter)));
                    Assert.That(indentation.PrefixLength, Is.EqualTo(lineBreakLength + indents.Length));
                    Assert.That(state.Indentation.IndentCharacter, Is.Null);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void TryRead_ShouldHonorOffset()
        {
            const string c_prefix = "prefix";

            using SourceReader source = new(new StringReader($"{c_prefix}\n  span"));

            TokenizationResult result = LineIndentation.TryRead
            (
                new LexerState
                (
                    source,
                    new DiagnosticBag(),
                    new StringBuilderPool()
                ),
                c_prefix.Length,
                out LineIndentation indentation
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(indentation, Is.EqualTo(new LineIndentation(1, 2, ' ')));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("\n \t\n", 1)]
        [TestCase("\r\n\t \r\n", 2)]
        public static void TryRead_ShouldIgnoreMixedWhitespaceOnBlankLines(string input, int lineBreakLength)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = new
            (
                source,
                new DiagnosticBag(),
                new StringBuilderPool()
            );
            state.Indentation.IndentCharacter = ' ';

            TokenizationResult result = LineIndentation.TryRead(state, out LineIndentation indentation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(indentation, Is.EqualTo(new LineIndentation(lineBreakLength, 2, null)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("\n \tspan", null, 2, TestName = "TryRead_ShouldRejectMixedCharactersWithinIndentation")]
        [TestCase("\n\tspan", ' ', 1, TestName = "TryRead_ShouldRejectIndentationCharacterChange")]
        public static void TryRead_ShouldRejectMixedIndentation(string input, char? indentCharacter, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = new
            (
                source,
                new DiagnosticBag(),
                new StringBuilderPool()
            );
            state.Indentation.IndentCharacter = indentCharacter;

            TokenizationResult result = LineIndentation.TryRead(state, out LineIndentation indentation);

            Assert.That(result, Is.EqualTo(TokenizationResult.Error));
            Assert.That(indentation, Is.EqualTo(default(LineIndentation)));
            Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
            Diagnostic error = state.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
                    Assert.That(error.Code, Is.EqualTo("PUG002"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, expectedColumn)));
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(indentCharacter));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
