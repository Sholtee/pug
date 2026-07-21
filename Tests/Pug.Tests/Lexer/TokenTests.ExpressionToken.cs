/********************************************************************************
* TokenTests.ExpressionToken.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class ExpressionTokenTests : TokenTest
    {
        [Test]
        public static void ReadExpression_ShouldReadPrefixAtNonZeroOffset()
        {
            const string c_expression = "(await GetClassAsync()).Value";
            string input = $"class={c_expression} next";
            int start = input.IndexOf(c_expression, StringComparison.Ordinal);
            SourceReader source = new(new StringReader(input));

            ExpressionSyntax value = ExpressionToken.ReadExpression(source, start, out int tokenEnd);

            Assert.That(value.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadCSharpStringLiteral()
        {
            const string c_expression = "\"She said \\\"hi\\\"\"";
            string input = $"title={c_expression} next";
            int start = input.IndexOf(c_expression, StringComparison.Ordinal);
            SourceReader source = new(new StringReader(input));

            ExpressionSyntax value = ExpressionToken.ReadExpression(source, start, out int tokenEnd);

            Assert.That(value.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadSimpleExpression()
        {
            const string
                c_expression = "model.Item",
                c_input = c_expression + ", next";

            SourceReader source = new(new StringReader(c_input));

            ExpressionSyntax value = ExpressionToken.ReadExpression(source, 0, out int tokenEnd);

            Assert.That(value.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadComplexExpression()
        {
            const string c_expression = "model.Value + other";
            SourceReader source = new(new StringReader(c_expression));

            ExpressionSyntax value = ExpressionToken.ReadExpression(source, 0, out int tokenEnd, consumeFullText: true);

            Assert.That(value.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadExpression_ShouldConsumeFullLineAndTrimOuterWhitespaceTrivia(string lineBreak)
        {
            const string c_expression = " \titems \t";
            SourceReader source = new(new StringReader(c_expression + lineBreak + "next"));

            ExpressionSyntax value = ExpressionToken.ReadExpression(source, 0, out int tokenEnd, consumeFullText: true);

            Assert.That(value.ToFullString(), Is.EqualTo("items"));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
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
        [TestCase("return", 1)]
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
        public static void ReadExpression_ShouldThrowForReservedKeywordBeforeTerminator()
        {
            SourceReader source = new(new StringReader("return}"));

            LexerException error = Assert.Throws<LexerException>
            (
                () => ExpressionToken.ReadExpression(source, 0, '}', out _)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("true")]
        [TestCase("null")]
        [TestCase("int.MaxValue")]
        [TestCase("this.Value")]
        public static void ReadExpression_ShouldAllowReservedKeywordsInValidExpressions(string input)
        {
            SourceReader source = new(new StringReader(input));

            ExpressionSyntax value = ExpressionToken.ReadExpression(source, 0, out int tokenEnd, consumeFullText: true);

            Assert.That(value.ToFullString(), Is.EqualTo(input));
            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        [Test]
        public static void ReadExpression_ShouldReadUntilExpectedTerminator()
        {
            const string c_value = " new { Text = \"not }\" } ";
            string input = $"#{{{c_value}}} tail";
            SourceReader source = new(new StringReader(input));

            ExpressionSyntax expression = ExpressionToken.ReadExpression(source, 2, '}', out int tokenEnd);

            Assert.That(expression.ToFullString(), Is.EqualTo("new { Text = \"not }\" }"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldAllowWhitespacesBeforeTerminator()
        {
            const string
                c_expression = "  expression    ",
                c_input = "(" + c_expression + ") tail";

            SourceReader source = new(new StringReader(c_input));

            ExpressionSyntax value = ExpressionToken.ReadExpression(source, 1, ')', out int tokenEnd);

            Assert.That(value.ToFullString(), Is.EqualTo("expression"));
            Assert.That(tokenEnd, Is.EqualTo(c_input.IndexOf(" tail", StringComparison.Ordinal)));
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
