/********************************************************************************
* TokenTests.Each.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class EachTokenTests : TokenTest
    {
        [TestCase("each item in items", "item", null, "items")]
        [TestCase("for item in items", "item", null, "items")]
        [TestCase("for item in items\t", "item", null, "items")]
        [TestCase("for item in (await GetItems()) ", "item", null, "(await GetItems())")]
        [TestCase("each item, index in items", "item", "index", "items")]
        [TestCase("for item,\tindex in items", "item", "index", "items")]
        [TestCase("for item, index in items\t", "item", "index", "items")]
        [TestCase("for item,index in (await GetItems()) ", "item", "index", "(await GetItems())")]
        public static void TryTokenize_ShouldReturnEachToken(string input, string value, string? key, string code)
        {
            SourceReader source = new(new StringReader(input));

            EachToken token = AssertExpressionToken<EachToken>
            (
                AssertTokenizes<EachToken>(new LexerState(source)),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                code
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value, Is.EqualTo(value));
                    Assert.That(token.Key, Is.EqualTo(key));
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string c_expression = "GetItems(Model[GetIndex(\"not ]\")], \"not )\")";
            string input = $"each _item, index0 in {c_expression}";

            SourceReader source = new(new StringReader(input));

            EachToken token = AssertExpressionToken<EachToken>
            (
                AssertTokenizes<EachToken>(new LexerState(source)),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value, Is.EqualTo("_item"));
                    Assert.That(token.Key, Is.EqualTo("index0"));
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        [TestCase(" \t", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndLf")]
        [TestCase(" \t", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string c_code = "items";
            string expectedCode = c_code + trailingWhitespace;
            string input = "each item in " + expectedCode + lineBreak + "p= item";

            SourceReader source = new(new StringReader(input));

            EachToken token = AssertExpressionToken<EachToken>
            (
                AssertTokenizes<EachToken>(new LexerState(source)),
                new SourceLocation(1, 1),
                new SourceLocation(1, expectedCode.Length + 14),
                c_code
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value, Is.EqualTo("item"));
                    Assert.That(token.Key, Is.Null);
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, expectedCode.Length + 14)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("foreach item in items")]
        [TestCase("item in items")]
        public static void TryTokenize_ShouldRejectNonEachToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            AssertRejects<EachToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldStopKeywordLookaheadAtLineBreak()
        {
            SourceReader source = new(new StringReader("div\ndiv"), minReadBufferLength: 1);

            AssertRejects<EachToken>(new LexerState(source));

            Assert.That(source.RetainedLength, Is.EqualTo(4));
        }

        [TestCase("each", 5)]
        [TestCase("each\n", 5)]
        [TestCase("each ", 6)]
        [TestCase("each 1item in items", 6)]
        [TestCase("for", 4)]
        [TestCase("for\n", 4)]
        [TestCase("for ", 5)]
        [TestCase("for 1item in items", 5)]
        [TestCase("each item, 1index in items", 12)]
        [TestCase("for item, 1index in items", 11)]
        public static void TryTokenize_ShouldThrowForInvalidIdentifier(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<EachToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.EachToken_InvalidIdentifier));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("each item of items", 11)]
        [TestCase("each item, index items", 18)]
        [TestCase("for item of items", 10)]
        [TestCase("for item, index items", 17)]
        public static void TryTokenize_ShouldThrowForMissingInKeyword(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<EachToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.EachToken_MissingInKeyword));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("each item in", 13)]
        [TestCase("each item in ", 14)]
        [TestCase("each item in items[0", 21)]
        [TestCase("each item in (items\n)", 20)]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<EachToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
