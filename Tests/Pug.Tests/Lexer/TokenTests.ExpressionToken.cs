/********************************************************************************
* TokenTests.ExpressionToken.cs                                                 *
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
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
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
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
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
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadComplexExpression()
        {
            const string expression = "model.Value + other";
            SourceReader source = new(new StringReader(expression));

            string value = ExpressionToken.ReadExpression(source, 0, out int tokenEnd, consumeFullText: true);

            Assert.That(value, Is.EqualTo(expression));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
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
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldRejectTrailingTokensWhenConsumingFullLine()
        {
            SourceReader source = new(new StringReader("items next"));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ExpressionToken.ReadExpression(source, 0, out _, consumeFullText: true)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase("")]
        [TestCase(" \t")]
        [TestCase("items[0")]
        [TestCase("model.")]
        [TestCase("'multiple characters'")]
        [TestCase("(items\nnext)")]
        public static void ReadExpression_ShouldThrowForInvalidCSharp(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ExpressionToken.ReadExpression(source, 0, out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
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
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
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
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [TestCase("#{name")]
        [TestCase("#{name next}")]
        public static void ReadExpression_ShouldThrowWithoutExpectedTerminator(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => ExpressionToken.ReadExpression(source, 2, '}', out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

    }
}
