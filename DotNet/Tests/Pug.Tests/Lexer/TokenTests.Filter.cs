/********************************************************************************
* TokenTests.Filter.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class FilterTokenTests : TokenTest
    {
        [TestCase(":m", "m")]
        [TestCase(":markdown", "markdown")]
        [TestCase(":Markdown", "Markdown")]
        [TestCase(":custom-filter", "custom-filter")]
        [TestCase(":filter_2", "filter_2")]
        public static void TryTokenize_ShouldReturnFilterToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<FilterToken>(CreateStateFor(source));
            Assert.That
            (
                token,
                Is.EqualTo(new FilterToken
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

        [TestCase(" ")]
        [TestCase("\t")]
        [TestCase("\n")]
        [TestCase("\r\n")]
        [TestCase("(option=true)")]
        [TestCase(":other")]
        [TestCase(".")]
        public static void TryTokenize_ShouldStopAfterFilterName(string remainder)
        {
            const string c_statement = ":markdown";
            using SourceReader source = new(new StringReader(c_statement + remainder));

            AssertTokenizes<FilterToken>(CreateStateFor(source));
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
                    Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
                }
            );
        }

        [TestCase("")]
        [TestCase(":")]
        [TestCase(":.")]
        [TestCase(": markdown")]
        [TestCase(":\tmarkdown")]
        [TestCase(":\nmarkdown")]
        [TestCase(" :markdown")]
        [TestCase("markdown")]
        public static void TryTokenize_ShouldRejectNonFilterToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<FilterToken>(CreateStateFor(source));
        }
    }
}
