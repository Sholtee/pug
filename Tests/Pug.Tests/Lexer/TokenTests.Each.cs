/********************************************************************************
* TokenTests.Each.cs                                                            *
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
    internal sealed class EachTokenTests : ExpressionTokenTest
    {
        [TestCase("each (Item item) in items", "Item item", null, "items")]
        [TestCase("for (Item item) in items", "Item item", null, "items")]
        [TestCase("for (Item item) in items\t", "Item item", null, "items")]
        [TestCase("for (Item item) in (await GetItems()) ", "Item item", null, "(await GetItems())")]
        [TestCase("each (Item item, int index) in items", "Item item", "int index", "items")]
        [TestCase("for (Item item,\tint index) in items", "Item item", "int index", "items")]
        [TestCase("for (Item item, int index) in items\t", "Item item", "int index", "items")]
        [TestCase("for (Dictionary<string, Item> item, long index) in (await GetItems()) ", "Dictionary<string, Item> item", "long index", "(await GetItems())")]
        public static void TryTokenize_ShouldReturnEachToken(string input, string value, string? key, string code)
        {
            using SourceReader source = new(new StringReader(input));

            EachToken token = AssertExpressionToken<EachToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                code
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value.ToString(), Is.EqualTo(value));
                    Assert.That(token.Key?.ToString(), Is.EqualTo(key));
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string c_expression = "GetItems(Model[GetIndex(\"not ]\")], \"not )\")";
            string input = $"each (Item _item, int index0) in {c_expression}";

            using SourceReader source = new(new StringReader(input));

            EachToken token = AssertExpressionToken<EachToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value.ToString(), Is.EqualTo("Item _item"));
                    Assert.That(token.Key?.ToString(), Is.EqualTo("int index0"));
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
            string input = "each (Item item) in " + expectedCode + lineBreak + "p= item";

            using SourceReader source = new(new StringReader(input));

            EachToken token = AssertExpressionToken<EachToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, expectedCode.Length + 21),
                c_code
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value.ToString(), Is.EqualTo("Item item"));
                    Assert.That(token.Key, Is.Null);
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, expectedCode.Length + 21)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("foreach item in items")]
        [TestCase("item in items")]
        public static void TryTokenize_ShouldRejectNonEachToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EachToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldStopKeywordLookaheadAtLineBreak()
        {
            using SourceReader source = new(new StringReader("div\ndiv"), minReadBufferLength: 1);

            AssertRejects<EachToken>(new LexerState(source));

            Assert.That(source.RetainedLength, Is.EqualTo(4));
        }

        [TestCase("each", 5)]
        [TestCase("each\n", 5)]
        [TestCase("each ", 6)]
        [TestCase("each Item item in items", 6)]
        [TestCase("for", 4)]
        [TestCase("for\n", 4)]
        [TestCase("for ", 5)]
        [TestCase("for Item item in items", 5)]
        [TestCase("each (int item", 15)]
        [TestCase("each () in items", 6)]
        [TestCase("each (var item) in items", 6)]
        [TestCase("each (int 1item) in items", 11)]
        [TestCase("each (int item, int index, int other) in items", 6)]
        [TestCase("each (ref int item) in items", 6)]
        [TestCase("each (int item = 0) in items", 6)]
        public static void TryTokenize_ShouldThrowForInvalidVariableDeclarations(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<EachToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.EachToken_InvalidVariableDeclarations));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("each (Item item) of items", 18)]
        [TestCase("each (Item item)", 17)]
        [TestCase("each (Item item, int index) items", 29)]
        [TestCase("for (Item item) of items", 17)]
        [TestCase("for (Item item, int index) items", 28)]
        public static void TryTokenize_ShouldThrowForMissingInKeyword(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<EachToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.EachToken_MissingInKeyword));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("each (Item item) in", 20)]
        [TestCase("each (Item item) in ", 21)]
        [TestCase("each (Item item) in items[0", 28)]
        [TestCase("each (Item item) in (items\n)", 27)]
        [TestCase("each (Item item) in items trailing", 27)]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<EachToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
