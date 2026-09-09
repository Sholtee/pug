/********************************************************************************
* TokenTests.FilteredInclude.cs                                                 *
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
    internal sealed class FilteredIncludeTokenTests : TokenTest
    {
        [TestCase("include:markdown", "markdown")]
        [TestCase("include:custom-filter", "custom-filter")]
        [TestCase("include:filter_2", "filter_2")]
        public static void TryTokenize_ShouldReturnFilteredIncludeToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<FilteredIncludeToken>(new LexerState(source));
            Assert.That
            (
                token,
                Is.EqualTo(new FilteredIncludeToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, input.Length + 1)
                    ),
                    Value = value
                })
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("(", TestName = "TryTokenize_ShouldStopAfterFilterName_BeforeArguments")]
        [TestCase(" article.md", TestName = "TryTokenize_ShouldStopAfterFilterName_BeforePath")]
        [TestCase("\n", TestName = "TryTokenize_ShouldStopAfterFilterName_BeforeLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopAfterFilterName_BeforeCrLf")]
        public static void TryTokenize_ShouldStopAfterFilterName(string remainder)
        {
            const string c_filteredInclude = "include:markdown";
            using SourceReader source = new(new StringReader(c_filteredInclude + remainder));

            Token token = AssertTokenizes<FilteredIncludeToken>(new LexerState(source));
            Assert.That
            (
                token,
                Is.EqualTo(new FilteredIncludeToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, c_filteredInclude.Length + 1)
                    ),
                    Value = "markdown"
                })
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_filteredInclude.Length + 1)));
            Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
        }

        [TestCase("")]
        [TestCase("include")]
        [TestCase("include markdown")]
        [TestCase(":markdown")]
        [TestCase("Include:markdown")]
        [TestCase(" include:markdown")]
        [TestCase("-include:markdown")]
        public static void TryTokenize_ShouldRejectNonFilteredIncludeToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<FilteredIncludeToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("include:")]
        [TestCase("include: article.md")]
        [TestCase("include:(breaks=true) article.md")]
        [TestCase("include:\n")]
        [TestCase("include:\r\n")]
        public static void TryTokenize_ShouldRejectEmptyFilterName(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<FilteredIncludeToken>(new LexerState(source))
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(FilterToken))));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 9)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
                }
            );
        }
    }
}
