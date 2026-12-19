/********************************************************************************
* TokenTests.Each.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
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
        [TestCase("each ((int Id, string Name) item) in items", "(int Id, string Name) item", null, "items")]
        [TestCase("each (Item item, (int Row, int Column) key) in items", "Item item", "(int Row, int Column) key", "items")]
        public static void TryTokenize_ShouldReturnToken(string input, string value, string? key, string code)
        {
            using SourceReader source = new(new StringReader(input));

            EachToken token = AssertExpressionToken<EachToken>
            (
                CreateStateFor(source),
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
        }

        [Test]
        public static void TryTokenize_ShouldPreserveIterationVariableSpans()
        {
            SourceDocument document = new("Page.pug");
            using SourceReader source = new
            (
                new StringReader("\n  for (Item item,   int index) in items"),
                document
            );
            source.Consume(3);

            EachToken token = (EachToken) AssertTokenizes<EachToken>
            (
                CreateStateFor(source)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value.SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(2, 8), new SourceLocation(2, 17))));
                    Assert.That(token.Key?.SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(2, 21), new SourceLocation(2, 30))));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpressionCompletely()
        {
            const string c_expression = "GetItems(Model[GetIndex(\"not ]\")], \"not )\")";
            string input = $"each (Item _item, int index0) in {c_expression}";

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<EachToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
        }

        [TestCase("", "\n")]
        [TestCase("", "\r\n")]
        [TestCase(" \t", "\n")]
        [TestCase(" \t", "\r\n")]
        public static void TryTokenize_ShouldLeaveLineBreakUnread(string trailingWhitespace, string lineBreak)
        {
            string tokenText = "each (Item item) in items" + trailingWhitespace;

            using SourceReader source = new(new StringReader(tokenText + lineBreak + "p= item"));

            AssertExpressionToken<EachToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, tokenText.Length + 1),
                "items"
            );
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("items", "")]
        [TestCase("items", " \t")]
        [TestCase("condition ? first : second", " ")]
        public static void TryTokenize_ShouldLeaveBlockExpansionUnread(string expression, string trailingWhitespace)
        {
            string tokenText = $"each (Item item) in {expression}{trailingWhitespace}";

            using SourceReader source = new(new StringReader(tokenText + ": p= item"));

            AssertExpressionToken<EachToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, tokenText.Length + 1),
                expression
            );
            Assert.That(source.Peek(0), Is.EqualTo(':'));
        }

        [TestCase("")]
        [TestCase("foreach item in items")]
        [TestCase("item in items")]
        [TestCase("eacher (Item item) in items")]
        [TestCase("EACH (Item item) in items")]
        public static void TryTokenize_ShouldRejectNonMatchingInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EachToken>(CreateStateFor(source));
        }

        // A rejected prefix may fill through the delimiter, but lookahead must not read the following line.
        [Test]
        public static void TryTokenize_ShouldStopKeywordLookaheadAtLineBreak()
        {
            using SourceReader source = new(new StringReader("div\ndiv"), minReadBufferLength: 1);

            AssertRejects<EachToken>(CreateStateFor(source));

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
        [TestCase("each () in items", 6)]
        [TestCase("each (var item) in items", 6)]
        [TestCase("each (int item, int index, int other) in items", 6)]
        [TestCase("each (ref int item) in items", 6)]
        [TestCase("each (int item = 0) in items", 6)]
        [TestCase("each ([Attribute] int item) in items", 6)]
        [TestCase("each (Item item, var index) in items", 6)]
        [TestCase("each (Item item, ref int index) in items", 6)]
        [TestCase("each (Item item, int index = 0) in items", 6)]
        public static void TryTokenize_ShouldReportInvalidDeclarationDiagnostic(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<EachToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.EachToken_InvalidVariableDeclarations));
                    Assert.That(error.Code, Is.EqualTo("PUG009"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("each (Item item) of items", 18)]
        [TestCase("each (Item item)", 17)]
        [TestCase("each (Item item, int index) items", 29)]
        [TestCase("for (Item item) of items", 17)]
        [TestCase("for (Item item, int index) items", 28)]
        public static void TryTokenize_ShouldReportMissingInKeywordAtKeywordLocation(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<EachToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.EachToken_MissingInKeyword));
                    Assert.That(error.Code, Is.EqualTo("PUG010"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("each (Item item) in", 20, "CS1733")]
        [TestCase("each (Item item) in ", 21, "CS1733")]
        [TestCase("each (Item item) in items[0", 28, "CS1003")]
        [TestCase("each (Item item) in (items\n)", 27, "CS1026")]
        [TestCase("each (Item item) in items trailing", 27, "PUG005")]
        public static void TryTokenize_ShouldReportInvalidIterableAtExpressionError(string input, int expectedColumn, string expectedCode)
        {
            using SourceReader source = new(new StringReader(input));

            AssertTokenizesWithError<EachToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        // Roslyn inserts a missing closing bracket, and the recovered tree remains on the token.
        [Test]
        public static void TryTokenize_ShouldRetainRecoveredMalformedIterable()
        {
            using SourceReader source = new(new StringReader("each (Item item) in items[0"));

            EachToken token = AssertTokenizesWithError<EachToken>(CreateStateFor(source), out _);

            Assert.That(token.Expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
        }

        [TestCase("each")]
        [TestCase("for")]
        public static void TryTokenize_ShouldPreserveDeclarationsWhenIterableMissing(string keyword)
        {
            using SourceReader source = new(new StringReader($"{keyword} (Item item, int index) in "));

            EachToken token = AssertTokenizesWithError<EachToken>(CreateStateFor(source), out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value.ToString(), Is.EqualTo("Item item"));
                    Assert.That(token.Key?.ToString(), Is.EqualTo("int index"));
                }
            );
        }

        // Once the iterable becomes invalid, an apparent expansion remains part of the damaged header until the line ends.
        [TestCase("items trailing: p= item")]
        [TestCase("items + : p= item")]
        public static void TryTokenize_ShouldConsumeMalformedHeaderThroughLineEnd(string iterable)
        {
            string tokenText = $"each (Item item) in {iterable}";
            using SourceReader source = new(new StringReader(tokenText + "\np Next"));

            EachToken token = AssertTokenizesWithError<EachToken>(CreateStateFor(source), out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, tokenText.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Peek(0), Is.EqualTo('\n'));
                }
            );
        }

        // A continuation keeps the next physical line in the damaged header, but not the following statement.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldConsumeMalformedContinuationThroughLastLine(string lineBreak)
        {
            const string c_secondLine = "    0";
            string input = "each (Item item) in items[`" + lineBreak + c_secondLine + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));

            EachToken token = AssertTokenizesWithError<EachToken>(CreateStateFor(source), out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, c_secondLine.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        // The missing closing bracket is diagnosed after the final continued line rather than at the first line break.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldLocateContinuedIterableErrorAfterFinalLine(string lineBreak)
        {
            using SourceReader source = new(new StringReader("each (Item item) in items[`" + lineBreak + "    0"));

            AssertTokenizesWithError<EachToken>(CreateStateFor(source), out Diagnostic error);

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 6)));
        }

        // The expansion starts after the continued expression closes on the final line.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldLeaveContinuedBlockExpansionUnread(string lineBreak)
        {
            const string c_secondLine = "    item)";
            string
                input = "each (Item item) in GetItems(`" + lineBreak + c_secondLine + ": p= item",
                expectedExpression = "GetItems( " + lineBreak + c_secondLine;

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<EachToken>
            (
                CreateStateFor(source),
                new SourceLocation(1, 1),
                new SourceLocation(2, c_secondLine.Length + 1),
                expectedExpression
            );
            Assert.That(source.Peek(0), Is.EqualTo(':'));
        }

        // Structural failures before iterable parsing leave the source at the original position for recovery.
        [TestCase("each (var item) in items")]
        [TestCase("each (Item item) of items")]
        public static void TryTokenize_ShouldLeaveSourceUnconsumedAfterEarlyHeaderError(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertReportsError<EachToken>(CreateStateFor(source));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
