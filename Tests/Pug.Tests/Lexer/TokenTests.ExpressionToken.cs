/********************************************************************************
* TokenTests.ExpressionToken.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class ExpressionTokenTests : TokenTest
    {
        [TestCase(" ")]
        [TestCase("\t")]
        [TestCase(" \t")]
        public static void TryReadExpression_ShouldExcludeTrailingSeparatorWhitespaceFromTokenEndAtNonZeroOffset(string separatorWhitespace)
        {
            const string c_expression = "(await GetClassAsync()).Value";
            string input = $"class={c_expression}{separatorWhitespace}next";
            int start = input.IndexOf(c_expression, StringComparison.Ordinal);
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, start, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(start + c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldReadCSharpStringLiteral()
        {
            const string c_expression = "\"She said \\\"hi\\\"\"";
            string input = $"title={c_expression} next";
            int start = input.IndexOf(c_expression, StringComparison.Ordinal);
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, start, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldReadSimpleExpression()
        {
            const string
                c_expression = "model.Item",
                c_input = c_expression + ", next";

            using SourceReader source = new(new StringReader(c_input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldReadComplexExpression()
        {
            const string c_expression = "model.Value + other";
            using SourceReader source = new(new StringReader(c_expression));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldReadExplicitlyContinuedLines(string lineBreak)
        {
            string
                expression = $"items.Count > 0`{lineBreak}    && items[0] is not null`{lineBreak}    && enabled",
                input = $"{expression}{lineBreak}, next";

            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(expression.Replace('`', ' ')));
            Assert.That(tokenEnd, Is.EqualTo(expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldConsumeFullLineAndTrimOuterWhitespaceTrivia(string lineBreak)
        {
            const string c_expression = " \titems \t";
            using SourceReader source = new(new StringReader(c_expression + lineBreak + "next"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo("items"));
            Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldRequireContinuationMarkerImmediatelyBeforeLineBreak(string lineBreak)
        {
            const string c_firstLine = "items.Count > 0` ";
            using SourceReader source = new(new StringReader(c_firstLine + lineBreak + "&& enabled"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, c_firstLine.Length - 1)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldRejectTrailingTokensWhenConsumingFullLine()
        {
            using SourceReader source = new(new StringReader("items next"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();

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
        public static void TryReadExpression_ShouldReportErrorForInvalidCSharp(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldReportErrorForReservedKeywordBeforeTerminator()
        {
            using SourceReader source = new(new StringReader("return}"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("true")]
        [TestCase("null")]
        [TestCase("int.MaxValue")]
        [TestCase("this.Value")]
        public static void TryReadExpression_ShouldAllowReservedKeywordsInValidExpressions(string input)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(input));
            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        [Test]
        public static void TryReadExpression_ShouldReadUntilExpectedTerminator()
        {
            const string c_value = " new { Text = \"not }\" } ";
            string input = $"#{{{c_value}}} tail";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(expression!.Syntax.ToFullString(), Is.EqualTo("new { Text = \"not }\" }"));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldReadContinuedLineBeforeExpectedTerminator(string lineBreak)
        {
            const string
                c_firstLine = "items.Count > 0`",
                c_secondLine = "    && enabled";

            string
                expression = c_firstLine + lineBreak + c_secondLine,
                input = "#{" + expression + "} tail",
                expected = "items.Count > 0 " + lineBreak + c_secondLine;

            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(expected));
            Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldAllowWhitespacesBeforeTerminator()
        {
            const string
                c_expression = "  expression    ",
                c_input = "(" + c_expression + ") tail";

            using SourceReader source = new(new StringReader(c_input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 1, ')', out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.That(state.Diagnostics.Count, Is.Zero);

            Assert.That(value!.Syntax.ToFullString(), Is.EqualTo("expression"));
            Assert.That(tokenEnd, Is.EqualTo(c_input.IndexOf(" tail", StringComparison.Ordinal)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldReportErrorWithoutExpectedTerminator()
        {
            using SourceReader source = new(new StringReader("#{name"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldReportErrorForInvalidExpressionBeforeExpectedTerminator()
        {
            const string c_input = "#{name next}";
            using SourceReader source = new(new StringReader(c_input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 8)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

    }
}
