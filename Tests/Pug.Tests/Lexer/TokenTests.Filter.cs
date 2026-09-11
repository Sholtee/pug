/********************************************************************************
* TokenTests.Filter.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class FilterTokenTests : TokenTest
    {
        [TestCase(":markdown", "markdown")]
        [TestCase(":custom-filter", "custom-filter")]
        [TestCase(":filter_2", "filter_2")]
        public static void TryTokenize_ShouldReturnFilterToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<FilterToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new FilterToken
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

        [TestCase(" ", TestName = "TryTokenize_ShouldStopBeforeTrailingSpace")]
        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopAfterFilterName(string remainder)
        {
            const string c_statement = ":markdown";
            using SourceReader source = new(new StringReader(c_statement + remainder));

            Token token = AssertTokenizes<FilterToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new FilterToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, c_statement.Length + 1)
                    ),
                    Value = "markdown"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
            Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
        }

        [TestCase("")]
        [TestCase(":")]
        [TestCase(":.")]
        [TestCase(" :markdown")]
        [TestCase("markdown")]
        public static void TryTokenize_ShouldRejectNonFilterToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<FilterToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
