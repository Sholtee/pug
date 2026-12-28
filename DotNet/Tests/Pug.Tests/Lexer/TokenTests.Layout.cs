/********************************************************************************
* TokenTests.Layout.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class LayoutTokenTests : TokenTest
    {
        [TestCase("  \n", "\n")]
        [TestCase("\t\r\n", "\r\n")]
        [TestCase(" \t", "")]
        public static void TrySkipBlankFirstLine_ShouldConsumeOnlyInlineWhitespace(string input, string expectedRemaining)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);
            List<Token> tokens = [];

            TokenizationResult result = LayoutToken.TrySkipBlankFirstLine(state, tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
                    Assert.That(source.ReadToEnd(), Is.EqualTo(expectedRemaining));
                    Assert.That(tokens, Is.Empty);
                    Assert.That(state.Diagnostics, Is.Empty);
                }
            );
        }

        [TestCase("", 0)]
        [TestCase("\n", 0)]
        [TestCase("  p", 0)]
        [TestCase("p \n", 1)]
        [TestCase("\n \n", 1)]
        public static void TrySkipBlankFirstLine_ShouldLeaveUnmatchedInputUntouched(string input, int offset)
        {
            using SourceReader source = new(new StringReader(input));
            SourceLocation start = source.Consume(offset);
            LexerState state = CreateStateFor(source);
            List<Token> tokens = [];

            TokenizationResult result = LayoutToken.TrySkipBlankFirstLine(state, tokens);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.NoMatch));
                    Assert.That(source.Location, Is.EqualTo(start));
                    Assert.That(tokens, Is.Empty);
                    Assert.That(state.Diagnostics, Is.Empty);
                }
            );
        }

        [TestCase("")]
        [TestCase("span")]
        [TestCase("  span")]
        public static void TryTokenize_ShouldRejectWithoutLineBreak(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<LayoutToken>(CreateStateFor(source));
        }

        [TestCase("\n \tspan")]
        [TestCase("\n\t span")]
        public static void TryTokenize_ShouldReportMixedIndentation(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<LayoutToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
                    Assert.That(error.Code, Is.EqualTo("PUG002"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 2)));
                }
            );
        }

        [TestCase("// comment\n\tcontent\np\n  span", 2)]
        [TestCase("// comment\n  content\np\n\tspan", 1)]
        [TestCase("script.\n\ttext\np\n  span", 2)]
        [TestCase("script.\n  text\np\n\tspan", 1)]
        [TestCase("-\n\tRender();\np\n  span", 2)]
        [TestCase("-\n  Render();\np\n\tspan", 1)]
        public static void Tokenize_ShouldIgnoreBlockContentIndentation(string input, int expectedWidth)
        {
            using SourceReader source = new(new StringReader(input));

            IndentToken indent = Tokenize(source)
                .OfType<IndentToken>()
                .Single();

            Assert.That(indent.Width, Is.EqualTo(expectedWidth));
        }
    }
}
