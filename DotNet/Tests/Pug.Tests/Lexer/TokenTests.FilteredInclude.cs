/********************************************************************************
* TokenTests.FilteredInclude.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class FilteredIncludeTokenTests : TokenTest
    {
        [TestCase("include:markdown", "markdown")]
        [TestCase("include:custom-filter", "custom-filter")]
        [TestCase("include:filter_2", "filter_2")]
        [TestCase("include:Markdown", "Markdown")]
        public static void TryTokenize_ShouldReturnToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<FilteredIncludeToken>(CreateStateFor(source));

            Assert.That
            (
                token,
                Is.EqualTo(new FilteredIncludeToken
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
        }

        [TestCase("")]
        [TestCase("(")]
        [TestCase(" article.md")]
        [TestCase("\tarticle.md")]
        [TestCase(".")]
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopAfterFilterName(string remainder)
        {
            const string c_filteredInclude = "include:markdown";
            using SourceReader source = new(new StringReader(c_filteredInclude + remainder));

            AssertTokenizes<FilteredIncludeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_filteredInclude.Length + 1)));
                    Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
                }
            );
        }

        [TestCase("")]
        [TestCase("include")]
        [TestCase("include markdown")]
        [TestCase(":markdown")]
        [TestCase("Include:markdown")]
        [TestCase(" include:markdown")]
        [TestCase("-include:markdown")]
        public static void TryTokenize_ShouldRejectInvalidPrefix(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<FilteredIncludeToken>(CreateStateFor(source));
        }

        [TestCase("include:")]
        [TestCase("include: article.md")]
        [TestCase("include:\tarticle.md")]
        [TestCase("include:(breaks=true) article.md")]
        [TestCase("include:.")]
        [TestCase("include:\n")]
        [TestCase("include:\r\n")]
        public static void TryTokenize_ShouldReportMissingFilterName(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<FilteredIncludeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(FilterToken))));
                    Assert.That(error.Code, Is.EqualTo("PUG001"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 9)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldNotConsumeOnError()
        {
            const string c_input = "include: article.md";
            using SourceReader source = new(new StringReader(c_input));

            AssertReportsError<FilteredIncludeToken>(CreateStateFor(source));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
