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
        [TestCase("")]
        [TestCase(" \t")]
        [TestCase("model.")]
        [TestCase("items[0")]
        public static void ReadLineExpression_ShouldRetainMalformedSyntax(string expressionText)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));

            ExpressionToken.ReadLineExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            // Roslyn inserts a missing node or final token instead of discarding the malformed expression.
            Assert.That(expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
        }

        [TestCase("", 7)]
        [TestCase(" \t", 9)]
        [TestCase("model.", 13)]
        [TestCase("items[0", 14)]
        public static void ReadLineExpression_ShouldLocateMalformedSyntax(string expressionText, int expectedColumn)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, 6, out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("")]
        [TestCase("items[0")]
        [TestCase("name extra")]
        public static void ReadLineExpression_ShouldStopAtMalformedLineEnd(string expressionText)
        {
            string input = "value=" + expressionText;
            using SourceReader source = new(new StringReader(input + "\nnext"));

            ExpressionToken.ReadLineExpression(CreateStateFor(source), 6, out _, out int tokenEnd);

            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        [TestCase("name extra")]
        [TestCase("name \t extra")]
        public static void ReadLineExpression_ShouldRetainTrailingTokens(string expressionText)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));

            ExpressionToken.ReadLineExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            Assert.Multiple
            (
                () =>
                {
                    // Unexpected trailing tokens survive as skipped trivia on the parsed expression.
                    Assert.That(expression.Syntax.ContainsSkippedText, Is.True);
                    Assert.That(expression.ToFullString(), Is.EqualTo(expressionText));
                }
            );
        }

        [TestCase("name extra", 12)]
        [TestCase("name \t extra", 14)]
        public static void ReadLineExpression_ShouldLocateTrailingToken(string expressionText, int expectedColumn)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, 6, out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            // Roslyn reports the valid expression's start; the lexer points at the first unexpected token.
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
        }

        [TestCase("'multiple characters'")]
        [TestCase("'multiple characters' \t")]
        public static void ReadLineExpression_ShouldKeepLeadingErrorLocation(string expressionText)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, 6, out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            // The invalid literal starts at offset zero; trailing whitespace is not an unexpected token.
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadLineExpression_ShouldPreserveContinuedSourceSpan(string lineBreak)
        {
            string expressionText = $"items +`{lineBreak}    other.";
            using SourceReader source = new(new StringReader("value=" + expressionText));

            ExpressionToken.ReadLineExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            Assert.Multiple
            (
                () =>
                {
                    // Replacing the continuation marker with one space preserves source offsets.
                    Assert.That(expression.ToFullString(), Is.EqualTo(expressionText.Replace('`', ' ')));
                    Assert.That(expression.SourceSpan!.Value.Start, Is.EqualTo(new SourceLocation(1, 7)));
                    Assert.That(expression.SourceSpan!.Value.End, Is.EqualTo(new SourceLocation(2, 11)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadLineExpression_ShouldLocateContinuedError(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"value=items +`{lineBreak}    other."));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, 6, out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
        }

        [TestCase("ready")]
        [TestCase("enabled ? first : second")]
        [TestCase("Select(\"a:b\")")]
        public static void ReadBlockExpression_ShouldStopAtInlineExpansion(string expressionText)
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
                    // Colons belonging to C# stay inside the expression; only the expansion colon ends it.
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + expressionText.Length + c_separator.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [TestCase("")]
        [TestCase("items[0")]
        [TestCase("model.: p content")]
        [TestCase("ready next: p content")]
        [TestCase("ready \t next: p content")]
        public static void ReadBlockExpression_ShouldStopAtMalformedLineEnd(string headerText)
        {
            string input = "value=" + headerText;
            using SourceReader source = new(new StringReader(input + "\nnext"));

            ExpressionToken.ReadBlockExpression(CreateStateFor(source), 6, out _, out int tokenEnd);

            // An apparent expansion after malformed syntax or trailing text belongs to this header.
            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        [TestCase("")]
        [TestCase("items[0")]
        [TestCase("model.: p content")]
        public static void ReadBlockExpression_ShouldRetainMalformedSyntax(string headerText)
        {
            using SourceReader source = new(new StringReader("value=" + headerText));

            ExpressionToken.ReadBlockExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            // Missing C# tokens remain represented in the recovered syntax.
            Assert.That(expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
        }

        [TestCase("", 7)]
        [TestCase("items[0", 14)]
        [TestCase("model.: p content", 13)]
        public static void ReadBlockExpression_ShouldLocateMalformedSyntax(string headerText, int expectedColumn)
        {
            using SourceReader source = new(new StringReader("value=" + headerText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, 6, out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("ready next: p content", 13)]
        [TestCase("ready \t next: p content", 15)]
        public static void ReadBlockExpression_ShouldLocateTrailingToken(string headerText, int expectedColumn)
        {
            using SourceReader source = new(new StringReader("value=" + headerText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, 6, out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [Test]
        public static void ReadBlockExpression_ShouldRetainValidPrefix()
        {
            using SourceReader source = new(new StringReader("value=ready next: p content"));

            ExpressionToken.ReadBlockExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            // Block headers retain the parsed prefix even though recovery consumes the rest of the line.
            Assert.That(expression.ToFullString(), Is.EqualTo("ready"));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadBlockExpression_ShouldStopAtMalformedContinuationEnd(string lineBreak)
        {
            string input = $"value=ready &&`{lineBreak}    other.: p content";
            using SourceReader source = new(new StringReader(input + lineBreak + "next"));

            ExpressionToken.ReadBlockExpression(CreateStateFor(source), 6, out _, out int tokenEnd);

            // The malformed continuation includes the apparent expansion, but stops before the next statement.
            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadBlockExpression_ShouldLocateContinuedError(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"value=ready &&`{lineBreak}    other.: p content"));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, 6, out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
        }

        [TestCase("")]
        [TestCase("model.")]
        [TestCase("items +")]
        public static void TryReadExpression_ShouldRecoverBeforeTerminator(string expressionText)
        {
            using SourceReader source = new(new StringReader($"#{{{expressionText}}} suffix"));

            bool result = ExpressionToken.TryReadExpression(CreateStateFor(source), 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.That(expression, Is.Not.Null);
            Assert.Multiple
            (
                () =>
                {
                    // A recognized terminator makes malformed syntax recoverable.
                    Assert.That(result, Is.True);
                    Assert.That(expression!.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
                    Assert.That(tokenEnd, Is.EqualTo(expressionText.Length + 3));
                }
            );
        }

        [TestCase("", 3)]
        [TestCase("model.", 9)]
        [TestCase("items +", 10)]
        public static void TryReadExpression_ShouldLocateErrorBeforeTerminator(string expressionText, int expectedColumn)
        {
            using SourceReader source = new(new StringReader($"#{{{expressionText}}} suffix"));
            LexerState state = CreateStateFor(source);

            ExpressionToken.TryReadExpression(state, 2, '}', out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, start, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, start, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, consumeFullText, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            bool result = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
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

            bool result = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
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

            bool result = ExpressionToken.TryReadExpression(state, start, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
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

            if (expectsTerminator)
                ExpressionToken.TryReadExpression(state, 6, '}', out _, out _);
            else
                ExpressionToken.TryReadExpression(state, 6, consumeFullText: false, out _, out _);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldRecoverContinuedExpression(string lineBreak)
        {
            string input = "value=items +`" + lineBreak + "    other.}";
            using SourceReader source = new(new StringReader(input));

            bool result = ExpressionToken.TryReadExpression(CreateStateFor(source), 6, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Assert.Multiple
            (
                () =>
                {
                    // The closer remains recognizable even after a malformed continued expression.
                    Assert.That(result, Is.True);
                    Assert.That(expression, Is.Not.Null);
                    Assert.That(tokenEnd, Is.EqualTo(input.Length));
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

            bool result = ExpressionToken.TryReadExpression(state, 0, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, terminator, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd),
                Is.True
            );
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

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 1, ')', out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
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

            bool result = ExpressionToken.TryReadExpression(state, 0, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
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

            bool result = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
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

            bool result = ExpressionToken.TryReadExpression(state, 2, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            SourceDiagnostic error = state.Diagnostics.ToReadOnlyList().Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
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
