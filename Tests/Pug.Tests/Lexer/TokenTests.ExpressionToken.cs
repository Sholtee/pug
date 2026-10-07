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
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class ExpressionTokenTests
    {
        [TestCase(" ")]
        [TestCase("\t")]
        [TestCase(" \t")]
        public static void ReadExpression_ShouldExcludeTrailingSeparatorWhitespaceFromTokenEndAtNonZeroOffset(string separatorWhitespace)
        {
            const string c_expression = "(await GetClassAsync()).Value";
            string input = $"class={c_expression}{separatorWhitespace}next";
            int start = input.IndexOf(c_expression, StringComparison.Ordinal);
            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, start, consumeFullText: false, out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(start + c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadCSharpStringLiteral()
        {
            const string c_expression = "\"She said \\\"hi\\\"\"";
            string input = $"title={c_expression} next";
            int start = input.IndexOf(c_expression, StringComparison.Ordinal);
            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, start, consumeFullText: false, out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadSimpleExpression()
        {
            const string
                c_expression = "model.Item",
                c_input = c_expression + ", next";

            using SourceReader source = new(new StringReader(c_input));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, 0, consumeFullText: false, out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldReadComplexExpression()
        {
            const string c_expression = "model.Value + other";
            using SourceReader source = new(new StringReader(c_expression));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, 0, consumeFullText: true, out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadExpression_ShouldReadExplicitlyContinuedLines(string lineBreak)
        {
            string
                expression = $"items.Count > 0`{lineBreak}    && items[0] is not null`{lineBreak}    && enabled",
                input = $"{expression}{lineBreak}, next";

            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, 0, consumeFullText: false, out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo(expression.Replace('`', ' ')));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadExpression_ShouldConsumeFullLineAndTrimOuterWhitespaceTrivia(string lineBreak)
        {
            const string c_expression = " \titems \t";
            using SourceReader source = new(new StringReader(c_expression + lineBreak + "next"));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, 0, consumeFullText: true, out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo("items"));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadExpression_ShouldRequireContinuationMarkerImmediatelyBeforeLineBreak(string lineBreak)
        {
            const string c_firstLine = "items.Count > 0` ";
            using SourceReader source = new(new StringReader(c_firstLine + lineBreak + "&& enabled"));
            LexerState state = new(source);

            SourceException error = Assert.Throws<SourceException>
            (
                () => ExpressionToken.ReadExpression(state, 0, consumeFullText: true, out _)
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, c_firstLine.Length - 1)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldRejectTrailingTokensWhenConsumingFullLine()
        {
            using SourceReader source = new(new StringReader("items next"));
            LexerState state = new(source);

            SourceException error = Assert.Throws<SourceException>
            (
                () => ExpressionToken.ReadExpression(state, 0, consumeFullText: true, out _)
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 7)));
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
            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);

            SourceException error = Assert.Throws<SourceException>
            (
                () => ExpressionToken.ReadExpression(state, 0, consumeFullText: false, out _)
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldThrowForReservedKeywordBeforeTerminator()
        {
            using SourceReader source = new(new StringReader("return}"));
            LexerState state = new(source);

            SourceException error = Assert.Throws<SourceException>
            (
                () => ExpressionToken.ReadExpression(state, 0, '}', out _)
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("true")]
        [TestCase("null")]
        [TestCase("int.MaxValue")]
        [TestCase("this.Value")]
        public static void ReadExpression_ShouldAllowReservedKeywordsInValidExpressions(string input)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, 0, consumeFullText: true, out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo(input));
            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        [Test]
        public static void ReadExpression_ShouldReadUntilExpectedTerminator()
        {
            const string c_value = " new { Text = \"not }\" } ";
            string input = $"#{{{c_value}}} tail";
            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> expression = ExpressionToken.ReadExpression(state, 2, '}', out int tokenEnd);

            Assert.That(expression.Syntax.ToFullString(), Is.EqualTo("new { Text = \"not }\" }"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadExpression_ShouldReadContinuedLineBeforeExpectedTerminator(string lineBreak)
        {
            const string
                c_firstLine = "items.Count > 0`",
                c_secondLine = "    && enabled";

            string
                expression = c_firstLine + lineBreak + c_secondLine,
                input = "#{" + expression + "} tail",
                expected = "items.Count > 0 " + lineBreak + c_secondLine;

            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, 2, '}', out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo(expected));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldAllowWhitespacesBeforeTerminator()
        {
            const string
                c_expression = "  expression    ",
                c_input = "(" + c_expression + ") tail";

            using SourceReader source = new(new StringReader(c_input));
            LexerState state = new(source);

            CSharpSyntax<ExpressionSyntax> value = ExpressionToken.ReadExpression(state, 1, ')', out int tokenEnd);

            Assert.That(value.Syntax.ToFullString(), Is.EqualTo("expression"));
            Assert.That(tokenEnd, Is.EqualTo(c_input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldThrowWithoutExpectedTerminator()
        {
            using SourceReader source = new(new StringReader("#{name"));
            LexerState state = new(source);

            SourceException error = Assert.Throws<SourceException>
            (
                () => ExpressionToken.ReadExpression(state, 2, '}', out _)
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadExpression_ShouldThrowForInvalidExpressionBeforeExpectedTerminator()
        {
            const string c_input = "#{name next}";
            using SourceReader source = new(new StringReader(c_input));
            LexerState state = new(source);

            SourceException error = Assert.Throws<SourceException>
            (
                () => ExpressionToken.ReadExpression(state, 2, '}', out _)
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 8)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

    }
}
