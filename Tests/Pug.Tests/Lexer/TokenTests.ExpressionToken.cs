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

        [TestCase("", 7)]
        [TestCase(" \t", 9)]
        [TestCase("model.", 13)]
        [TestCase("items[0", 14)]
        public static void ReadLineExpression_ShouldRetainMalformedSyntaxThroughLogicalLineBoundary(string expressionText, int expectedColumn)
        {
            const string c_prefix = "value=";
            string input = $"{c_prefix}{expressionText}\nnext";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, c_prefix.Length, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + expressionText.Length));
                    Assert.That(source.Peek(tokenEnd), Is.EqualTo('\n'));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("name extra", 12)]
        [TestCase("name \t extra", 14)]
        public static void ReadLineExpression_ShouldRetainTrailingTokensAndLocateFirstUnexpectedToken(string expressionText, int expectedColumn)
        {
            const string c_prefix = "value=";
            using SourceReader source = new(new StringReader(c_prefix + expressionText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, c_prefix.Length, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.Syntax, Is.InstanceOf<IdentifierNameSyntax>());
                    Assert.That(expression.Syntax.ContainsSkippedText, Is.True);
                    Assert.That(expression.ToFullString(), Is.EqualTo(expressionText));
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + expressionText.Length));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadLineExpression_ShouldPreserveMalformedContinuationOffsets(string lineBreak)
        {
            const string c_prefix = "value=";
            string
                expressionText = $"items +`{lineBreak}    other.",
                input = $"{c_prefix}{expressionText}{lineBreak}next";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, c_prefix.Length, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
                    Assert.That(expression.ToFullString(), Is.EqualTo(expressionText.Replace('`', ' ')));
                    Assert.That(expression.SourceSpan!.Value.Start, Is.EqualTo(new SourceLocation(1, 7)));
                    Assert.That(expression.SourceSpan!.Value.End, Is.EqualTo(new SourceLocation(2, 11)));
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + expressionText.Length));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("ready")]
        [TestCase("enabled ? first : second")]
        [TestCase("Select(\"a:b\")")]
        public static void ReadBlockExpression_ShouldStopBeforeValidInlineExpansion(string expressionText)
        {
            const string c_prefix = "value=", c_separator = " \t";
            string input = $"{c_prefix}{expressionText}{c_separator}: p content";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, c_prefix.Length, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.ToFullString(), Is.EqualTo(expressionText));
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + expressionText.Length + c_separator.Length));
                    Assert.That(source.Peek(tokenEnd), Is.EqualTo(':'));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("", 7)]
        [TestCase("items[0", 14)]
        [TestCase("model.: p content", 13)]
        public static void ReadBlockExpression_ShouldConsumeMalformedHeaderThroughLogicalLineBoundary(string headerText, int expectedColumn)
        {
            const string c_prefix = "value=";
            string input = $"{c_prefix}{headerText}\nnext";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, c_prefix.Length, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + headerText.Length));
                    Assert.That(source.Peek(tokenEnd), Is.EqualTo('\n'));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("ready next: p content", 13)]
        [TestCase("ready \t next: p content", 15)]
        public static void ReadBlockExpression_ShouldConsumeUnexpectedTrailingTextAndReportBoundary(string headerText, int expectedColumn)
        {
            const string c_prefix = "value=";
            string input = $"{c_prefix}{headerText}\nnext";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, c_prefix.Length, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.ToFullString(), Is.EqualTo("ready"));
                    Assert.That(expression.Syntax, Is.InstanceOf<IdentifierNameSyntax>());
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + headerText.Length));
                    Assert.That(source.Peek(tokenEnd), Is.EqualTo('\n'));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadBlockExpression_ShouldConsumeMalformedContinuationThroughInlineExpansion(string lineBreak)
        {
            const string c_prefix = "value=";
            string
                headerText = $"ready &&`{lineBreak}    other.: p content",
                input = $"{c_prefix}{headerText}{lineBreak}next";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, c_prefix.Length, out CSharpSyntax<ExpressionSyntax> expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + headerText.Length));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("", 3)]
        [TestCase("model.", 9)]
        [TestCase("items +", 10)]
        public static void TryReadExpression_ShouldRetainMalformedSyntaxBeforeRecognizedTerminator(string expressionText, int expectedColumn)
        {
            string input = $"#{{{expressionText}}} suffix";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.That(expression, Is.Not.Null);
            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.True);
                    Assert.That(expression!.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
                    Assert.That(tokenEnd, Is.EqualTo(expressionText.Length + 3));
                    Assert.That(source.Peek(tokenEnd), Is.EqualTo(' '));
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase(" ")]
        [TestCase("\t")]
        [TestCase(" \t")]
        public static void TryReadExpression_ShouldExcludeSeparatorWhitespace(string separatorWhitespace)
        {
            const string c_expression = "(await GetClassAsync()).Value";
            string input = $"class={c_expression}{separatorWhitespace}next";
            int start = input.IndexOf(c_expression, StringComparison.Ordinal);
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, start, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
                    Assert.That(tokenEnd, Is.EqualTo(start + c_expression.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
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
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
                    Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" next", StringComparison.Ordinal)));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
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
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
                    Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [Test]
        public static void TryReadExpression_ShouldReadComplexExpression()
        {
            const string c_expression = "model.Value + other";
            using SourceReader source = new(new StringReader(c_expression));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
                    Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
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
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(expression.Replace('`', ' ')));
                    Assert.That(tokenEnd, Is.EqualTo(expression.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldStopAtUncontinuedLineBreak(string lineBreak)
        {
            const string c_expression = "items";
            using SourceReader source = new(new StringReader(c_expression + lineBreak + "next"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(c_expression));
                    Assert.That(tokenEnd, Is.EqualTo(c_expression.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [TestCase(false, 7)]
        [TestCase(true, 9)]
        public static void TryReadExpression_ShouldTrimOuterWhitespace(bool consumeFullText, int expectedEnd)
        {
            using SourceReader source = new(new StringReader(" \titems \t"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo("items"));
                    Assert.That(tokenEnd, Is.EqualTo(expectedEnd));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldRejectWhitespaceAfterContinuationMarker(string lineBreak)
        {
            const string c_firstLine = "items.Count > 0` ";
            using SourceReader source = new(new StringReader(c_firstLine + lineBreak + "&& enabled"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, c_firstLine.Length - 1)));
                }
            );
        }

        [Test]
        public static void TryReadExpression_ShouldRejectTrailingTokensInFullLine()
        {
            using SourceReader source = new(new StringReader("items next"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
                }
            );
        }

        [TestCase("", 0, 1)]
        [TestCase(" \t", 0, 3)]
        [TestCase("items[0", 0, 8)]
        [TestCase("model.", 0, 7)]
        [TestCase("return", 0, 1)]
        [TestCase("'multiple characters'", 0, 1)]
        [TestCase("(items\nnext)", 0, 7)]
        [TestCase("value=model.", 6, 13)]
        [TestCase("value=return", 6, 7)]
        public static void TryReadExpression_ShouldReportErrorForInvalidCSharp(string input, int start, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, start, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("\n", false)]
        [TestCase("\r\n", false)]
        [TestCase("\n", true)]
        [TestCase("\r\n", true)]
        public static void TryReadExpression_ShouldLocateErrorsAfterContinuation(string lineBreak, bool expectsTerminator)
        {
            string input = "value=items +`" + lineBreak + "    other." + (expectsTerminator ? "}" : "");
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            CSharpSyntax<ExpressionSyntax>? expression;
            int tokenEnd;
            bool success = expectsTerminator
                ? ExpressionToken.TryReadExpression(state, 6, '}', out expression, out tokenEnd)
                : ExpressionToken.TryReadExpression(state, 6, consumeFullText: false, out expression, out tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.EqualTo(expectsTerminator));
                    Assert.That(expression is not null, Is.EqualTo(expectsTerminator));
                    Assert.That(tokenEnd, Is.EqualTo(expectsTerminator ? input.Length : 0));
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
                }
            );
        }

        [TestCase("items", false)]
        [TestCase("return", false)]
        [TestCase("items}", true)]
        [TestCase("items", true)]
        public static void TryReadExpression_ShouldPreserveReaderPosition(string input, bool expectsTerminator)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            if (expectsTerminator)
                ExpressionToken.TryReadExpression(state, 0, '}', out _, out _);
            else
                ExpressionToken.TryReadExpression(state, 0, consumeFullText: false, out _, out _);

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldReportErrorForReservedKeywordBeforeTerminator()
        {
            using SourceReader source = new(new StringReader("return}"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("true")]
        [TestCase("null")]
        [TestCase("int.MaxValue")]
        [TestCase("this.Value")]
        public static void TryReadExpression_ShouldAcceptKeywordExpressions(string input)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(input));
                    Assert.That(tokenEnd, Is.EqualTo(input.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [Test]
        public static void TryReadExpression_ShouldReadUntilTerminator()
        {
            const string c_value = " new { Text = \"not }\" } ";
            string input = $"#{{{c_value}}} tail";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression!.Syntax.ToFullString(), Is.EqualTo("new { Text = \"not }\" }"));
                    Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [TestCase("$\"{new { Text = \"}\" }.Text}\"")]
        [TestCase("@\"a\"\"}b\"")]
        [TestCase("\"\"\"literal } text\"\"\"")]
        public static void TryReadExpression_ShouldKeepStringBracesInsideExpression(string inputExpression)
        {
            string input = inputExpression + "} tail";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression!.Syntax.ToFullString(), Is.EqualTo(inputExpression));
                    Assert.That(tokenEnd, Is.EqualTo(inputExpression.Length + 1));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldReadContinuationBeforeTerminator(string lineBreak)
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
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(expected));
                    Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [TestCase("\n", '}')]
        [TestCase("\r\n", '}')]
        [TestCase("\n", ')')]
        [TestCase("\r\n", ')')]
        public static void TryReadExpression_ShouldReadIndentedTerminatorAfterContinuation(string lineBreak, char terminator)
        {
            string input = "value`" + lineBreak + "  " + terminator + " tail";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, terminator, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression!.Syntax.ToString(), Is.EqualTo("value"));
                    Assert.That(tokenEnd, Is.EqualTo(input.IndexOf(" tail", StringComparison.Ordinal)));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [Test]
        public static void TryReadExpression_ShouldAllowWhitespaceBeforeTerminator()
        {
            const string
                c_expression = "  expression    ",
                c_input = "(" + c_expression + ") tail";

            using SourceReader source = new(new StringReader(c_input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 1, ')', out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd);

            Assert.That(success, Is.True);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo("expression"));
                    Assert.That(tokenEnd, Is.EqualTo(c_input.IndexOf(" tail", StringComparison.Ordinal)));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldRejectTerminatorAfterUncontinuedLineBreak(string lineBreak)
        {
            string input = "value" + lineBreak + "  }";
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 0, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 6)));
                }
            );
        }

        [Test]
        public static void TryReadExpression_ShouldRejectMissingTerminator()
        {
            using SourceReader source = new(new StringReader("#{name"));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
                }
            );
        }

        [Test]
        public static void TryReadExpression_ShouldRejectUnexpectedTokenBeforeTerminator()
        {
            const string c_input = "#{name next}";
            using SourceReader source = new(new StringReader(c_input));
            LexerState state = CreateStateFor(source);

            bool success = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 8)));
                }
            );
        }
    }
}
