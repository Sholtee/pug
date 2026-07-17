/********************************************************************************
* TokenTests.Each.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class EachTokenTests
    {
        [TestCase("each item in items", "item", null, "items")]
        [TestCase("for item in items", "item", null, "items")]
        [TestCase("for item in items\t", "item", null, "items\t")]
        [TestCase("for item in (await GetItems()) ", "item", null, "(await GetItems()) ")]
        [TestCase("each item, index in items", "item", "index", "items")]
        [TestCase("for item,\tindex in items", "item", "index", "items")]
        [TestCase("for item, index in items\t", "item", "index", "items\t")]
        [TestCase("for item,index in (await GetItems()) ", "item", "index", "(await GetItems()) ")]
        public static void TryTokenize_ShouldReturnEachToken(string input, string value, string? key, string code)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(EachToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new EachToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = value,
                    Key = key,
                    Code = code
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string expression = "GetItems(Model[GetIndex(\"not ]\")], \"not )\")";
            string input = $"each _item, index0 in {expression}";

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(EachToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new EachToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = "_item",
                    Key = "index0",
                    Code = expression
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        [TestCase(" \t", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndLf")]
        [TestCase(" \t", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string code = "items";
            string expectedCode = code + trailingWhitespace;
            string input = "each item in " + expectedCode + lineBreak + "p= item";

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(EachToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new EachToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, expectedCode.Length + 14),
                    Value = "item",
                    Key = null,
                    Code = expectedCode
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, expectedCode.Length + 14)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("foreach item in items")]
        [TestCase("item in items")]
        public static void TryTokenize_ShouldRejectNonEachToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(EachToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase("each")]
        [TestCase("each ")]
        [TestCase("each 1item in items")]
        [TestCase("for")]
        [TestCase("for ")]
        [TestCase("for 1item in items")]
        [TestCase("each item, 1index in items")]
        [TestCase("for item, 1index in items")]
        public static void TryTokenize_ShouldThrowForInvalidIdentifier(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => TokenTest.TryTokenize(EachToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.EachToken_InvalidIdentifier));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase("each item of items")]
        [TestCase("each item, index items")]
        [TestCase("for item of items")]
        [TestCase("for item, index items")]
        public static void TryTokenize_ShouldThrowForMissingInKeyword(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => TokenTest.TryTokenize(EachToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.EachToken_MissingInKeyword));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase("each item in")]
        [TestCase("each item in ")]
        [TestCase("each item in items[0")]
        [TestCase("each item in (items\n)")]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => TokenTest.TryTokenize(EachToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
