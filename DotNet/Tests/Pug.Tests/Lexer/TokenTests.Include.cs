/********************************************************************************
* TokenTests.Include.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class IncludeTokenTests : TokenTest
    {
        [TestCase("include includes/nav.pug", "includes/nav.pug")]
        [TestCase("include  includes/nav.pug  ", "includes/nav.pug")]
        [TestCase("include \tincludes/nav.pug\t", "includes/nav.pug")]
        [TestCase("include\tincludes/nav.pug ", "includes/nav.pug")]
        [TestCase("include includes/main navigation.pug", "includes/main navigation.pug")]
        public static void TryTokenize_ShouldReturnIncludeToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IncludeToken>(CreateStateFor(source));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new IncludeToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, input.Length + 1)
                            ),
                            Value = value
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                }
            );
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCr")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_includeStatement = "include includes/nav.pug";
            string remainder = lineBreak + "p Next";
            string input = c_includeStatement + remainder;
            using SourceReader source = new(new StringReader(input));

            IncludeToken token = (IncludeToken) AssertTokenizes<IncludeToken>(CreateStateFor(source));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value, Is.EqualTo("includes/nav.pug"));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_includeStatement.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_includeStatement.Length + 1)));
                    Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
                }
            );
        }

        [TestCase("")]
        [TestCase("includeincludes/nav.pug")]
        [TestCase("Include includes/nav.pug")]
        [TestCase("include:plain includes/nav.pug")]
        [TestCase("include\r")]
        [TestCase(" includes/nav.pug")]
        [TestCase(" include includes/nav.pug")]
        [TestCase("-include includes/nav.pug")]
        public static void TryTokenize_ShouldRejectNonIncludeToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IncludeToken>(CreateStateFor(source));
        }

        [TestCase("include", 8)]
        [TestCase("include ", 9)]
        [TestCase("include  ", 10)]
        [TestCase("include \t", 10)]
        [TestCase("include\n", 8)]
        [TestCase("include\r\n", 8)]
        [TestCase("include \np Next", 9)]
        [TestCase("include\t\r\np Next", 9)]
        public static void TryTokenize_ShouldReportMissingPath(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<IncludeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, "include")));
                    Assert.That(error.Code, Is.EqualTo("PUG007"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
