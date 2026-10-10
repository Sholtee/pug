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
        public static void TryTokenize_ShouldReturnEachToken(string input, string value, string? key, string code)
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
        public static void TryTokenize_ShouldReadNestedExpression()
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
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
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
        public static void TryTokenize_ShouldStopBeforeBlockExpansion(string expression, string trailingWhitespace)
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
        public static void TryTokenize_ShouldRejectNonEachToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EachToken>(CreateStateFor(source));
        }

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
        [TestCase("each (int item", 15)]
        [TestCase("each () in items", 6)]
        [TestCase("each (var item) in items", 6)]
        [TestCase("each (int 1item) in items", 11)]
        [TestCase("each (int item, int index, int other) in items", 6)]
        [TestCase("each (ref int item) in items", 6)]
        [TestCase("each (int item = 0) in items", 6)]
        [TestCase("each ([Attribute] int item) in items", 6)]
        [TestCase("each (Item item, var index) in items", 6)]
        [TestCase("each (Item item, ref int index) in items", 6)]
        [TestCase("each (Item item, int index = 0) in items", 6)]
        public static void TryTokenize_ShouldReportInvalidDeclarations(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<EachToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.EachToken_InvalidVariableDeclarations));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("each (Item item) of items", 18)]
        [TestCase("each (Item item)", 17)]
        [TestCase("each (Item item, int index) items", 29)]
        [TestCase("for (Item item) of items", 17)]
        [TestCase("for (Item item, int index) items", 28)]
        public static void TryTokenize_ShouldReportMissingInKeyword(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<EachToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.EachToken_MissingInKeyword));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("each (Item item) in", 20)]
        [TestCase("each (Item item) in ", 21)]
        [TestCase("each (Item item) in items[0", 28)]
        [TestCase("each (Item item) in (items\n)", 27)]
        [TestCase("each (Item item) in items trailing", 27)]
        public static void TryTokenize_ShouldRetainTokenForInvalidExpression(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);
            SourceLocation expectedEnd = GetLineEndLocation(source, input);

            TokenizationResult result = EachToken.TryTokenize(state, out EachToken token);

            Assert.That(result, Is.EqualTo(TokenizationResult.Matched));
            Assert.That(state.Diagnostics.Count, Is.EqualTo(1));

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList()[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value.ToString(), Is.EqualTo("Item item"));
                    Assert.That(token.Key, Is.Null);
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(expectedEnd));
                    Assert.That(source.Location, Is.EqualTo(expectedEnd));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("each")]
        [TestCase("for")]
        public static void TryTokenize_ShouldPreserveDeclarationsWhenIterableIsMissing(string keyword)
        {
            string input = $"{keyword} (Item item, int index) in ";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            TokenizationResult result = EachToken.TryTokenize(state, out EachToken token);

            Assert.That(result, Is.EqualTo(TokenizationResult.Matched));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value.ToString(), Is.EqualTo("Item item"));
                    Assert.That(token.Key?.ToString(), Is.EqualTo("int index"));
                    Assert.That(token.Expression.Syntax.IsMissing, Is.True);
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(state.Diagnostics.Count, Is.EqualTo(1));
                }
            );
        }

        [TestCase("items trailing: p= item", false)]
        [TestCase("items + : p= item", true)]
        public static void TryTokenize_ShouldConsumeMalformedIterableIncludingApparentBlockExpansion(string iterable, bool endsWithMissingToken)
        {
            string tokenText = $"each (Item item) in {iterable}";
            using SourceReader source = new(new StringReader(tokenText + "\np Next"));
            LexerState state = CreateStateFor(source);

            TokenizationResult result = EachToken.TryTokenize(state, out EachToken token);

            Assert.That(result, Is.EqualTo(TokenizationResult.Matched));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.EqualTo(endsWithMissingToken));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, tokenText.Length + 1)));
                    Assert.That(source.Peek(0), Is.EqualTo('\n'));
                    Assert.That(state.Diagnostics.Count, Is.EqualTo(1));
                    Assert.That(state.Diagnostics.ToReadOnlyList()[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldRetainMalformedContinuedIterableAndStopBeforeNextStatement(string lineBreak)
        {
            const string c_secondLine = "    0";
            string input = "each (Item item) in items[`" + lineBreak + c_secondLine + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            TokenizationResult result = EachToken.TryTokenize(state, out EachToken token);

            Assert.That(result, Is.EqualTo(TokenizationResult.Matched));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Expression.Syntax.ContainsDiagnostics, Is.True);
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, c_secondLine.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                    Assert.That(state.Diagnostics.Count, Is.EqualTo(1));
                    Assert.That(state.Diagnostics.ToReadOnlyList()[0].Location, Is.EqualTo(new SourceLocation(2, c_secondLine.Length + 1)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeBlockExpansionAfterContinuedIterable(string lineBreak)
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

        [TestCase("each (var item) in items")]
        [TestCase("each (Item item) of items")]
        public static void TryTokenize_ShouldPreserveSourceOnError(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertReportsError<EachToken>(CreateStateFor(source));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
