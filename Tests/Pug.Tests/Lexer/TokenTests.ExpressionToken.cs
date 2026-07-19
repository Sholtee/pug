/********************************************************************************
* TokenTests.ExpressionToken.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class ExpressionTokenTests
    {
        [Test]
        public static void ReadExpression_ShouldReadPrefixAtNonZeroOffset()
        {
            const string expression = "(await GetClassAsync()).Value";
            string input = $"class={expression} next";
            int start = input.IndexOf(expression, StringComparison.Ordinal);
            SourceReader source = new(new StringReader(input));

            string value = ExpressionToken.ReadExpression(source, start, out int tokenEnd);

            Assert.That(value, Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadCSharpStringLiteral()
        {
            const string expression = "\"She said \\\"hi\\\"\"";
            string input = $"title={expression} next";
            int start = input.IndexOf(expression, StringComparison.Ordinal);
            SourceReader source = new(new StringReader(input));

            string value = ExpressionToken.ReadExpression(source, start, out int tokenEnd);

            Assert.That(value, Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadSimpleExpression()
        {
            const string
                expression = "model.Item",
                input = expression + ", next";

            SourceReader source = new(new StringReader(input));

            string value = ExpressionToken.ReadExpression(source, 0, out int tokenEnd);

            Assert.That(value, Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadComplexExpression()
        {
            const string expression = "model.Value + other";
            SourceReader source = new(new StringReader(expression));

            string value = ExpressionToken.ReadExpression(source, 0, out int tokenEnd, consumeFullText: true);

            Assert.That(value, Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadExpression_ShouldConsumeFullLineAndTrailingTrivia(string lineBreak)
        {
            const string expression = "items \t";
            SourceReader source = new(new StringReader(expression + lineBreak + "next"));

            string value = ExpressionToken.ReadExpression(source, 0, out int tokenEnd, consumeFullText: true);

            Assert.That(value, Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldRejectTrailingTokensWhenConsumingFullLine()
        {
            SourceReader source = new(new StringReader("items next"));

            LexerException error = Assert.Throws<LexerException>
            (
                () => ExpressionToken.ReadExpression(source, 0, out _, consumeFullText: true)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("", 1)]
        [TestCase(" \t", 3)]
        [TestCase("items[0", 8)]
        [TestCase("model.", 7)]
        [TestCase("'multiple characters'", 1)]
        [TestCase("(items\nnext)", 7)]
        public static void ReadExpression_ShouldThrowForInvalidCSharp(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => ExpressionToken.ReadExpression(source, 0, out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadUntilExpectedTerminator()
        {
            const string value = " new { Text = \"not }\" } ";
            string input = $"#{{{value}}} tail";
            SourceReader source = new(new StringReader(input));

            string expression = ExpressionToken.ReadExpression(source, 2, '}', out int tokenEnd);

            Assert.That(expression, Is.EqualTo(value));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldAllowWhitespacesBeforeTerminator()
        {
            const string
                expression = "  expression    ",
                input = "(" + expression + ") tail";

            SourceReader source = new(new StringReader(input));

            string value = ExpressionToken.ReadExpression(source, 1, ')', out int tokenEnd);

            Assert.That(value, Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("#{name", 7)]
        [TestCase("#{name next}", 8)]
        public static void ReadExpression_ShouldThrowWithoutExpectedTerminator(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => ExpressionToken.ReadExpression(source, 2, '}', out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

    }
}
