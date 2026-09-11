/********************************************************************************
* TokenTests.Include.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class IncludeTokenTests : TokenTest
    {
        [TestCase("include includes/nav.pug", "includes/nav.pug")]
        [TestCase("include  includes/nav.pug  ", "includes/nav.pug")]
        [TestCase("include \tincludes/nav.pug\t", "includes/nav.pug")]
        [TestCase("include\tincludes/nav.pug ", "includes/nav.pug")]
        public static void TryTokenize_ShouldReturnIncludeToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IncludeToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new IncludeToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, input.Length + 1)
                    ),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_includeStatement = "include includes/nav.pug";
            string input = c_includeStatement + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IncludeToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new IncludeToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, c_includeStatement.Length + 1)
                    ),
                    Value = "includes/nav.pug"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_includeStatement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("includeincludes/nav.pug")]
        [TestCase(" includes/nav.pug")]
        [TestCase(" include includes/nav.pug")]
        [TestCase("-include includes/nav.pug")]
        public static void TryTokenize_ShouldRejectNonIncludeToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IncludeToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("include", 8)]
        [TestCase("include ", 9)]
        [TestCase("include  ", 10)]
        [TestCase("include \t", 10)]
        [TestCase("include\n", 8)]
        [TestCase("include\r\n", 8)]
        public static void TryTokenize_ShouldRejectEmptyValue(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<IncludeToken>(new LexerState(source))
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, "include")));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
