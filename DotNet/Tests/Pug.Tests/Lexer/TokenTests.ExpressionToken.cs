/********************************************************************************
* TokenTests.ExpressionToken.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp.Syntax;
using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class ExpressionTokenTests : TokenTest
    {
        // Roslyn recovers malformed input with a missing node or final token instead of discarding it.
        [TestCase("")]
        [TestCase(" \t")]
        [TestCase("model.")]
        [TestCase("items[0")]
        public static void ReadLineExpression_ShouldRetainMalformedSyntax(string expressionText)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));

            ExpressionToken.ReadLineExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            Assert.That(expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
        }

        [TestCase("", 7, "CS1733")]
        [TestCase(" \t", 7, "CS1733")]
        [TestCase("model.", 13, "CS1001")]
        [TestCase("items[0", 14, "CS1003")]
        public static void ReadLineExpression_ShouldLocateMalformedSyntax(string expressionText, int expectedColumn, string expectedCode)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, 6, out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("")]
        [TestCase("items[0")]
        [TestCase("name extra")]
        [TestCase("return`\n  ")]
        [TestCase("return`\n  /* comment */")]
        [TestCase("return`\n`\n`\n")]
        public static void ReadLineExpression_ShouldStopAtMalformedLineEnd(string expressionText)
        {
            string input = "value=" + expressionText;
            using SourceReader source = new(new StringReader(input + "\nnext"));

            ExpressionToken.ReadLineExpression(CreateStateFor(source), 6, out _, out int tokenEnd);

            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        // Unexpected trailing tokens survive as skipped trivia on the parsed expression.
        [TestCase("name extra")]
        [TestCase("name \t extra")]
        [TestCase("return`\r\n")]
        [TestCase("return`\n  value")]
        public static void ReadLineExpression_ShouldRetainTrailingTokens(string expressionText)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));

            ExpressionToken.ReadLineExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.Syntax.ContainsSkippedText, Is.True);
                    Assert.That(expression.ToFullString(), Is.EqualTo(expressionText.Replace('`', ' ')));
                }
            );
        }

        // Roslyn reports the valid prefix; the lexer must point at the first unexpected token instead.
        [TestCase("name extra", 12)]
        [TestCase("name \t extra", 14)]
        public static void ReadLineExpression_ShouldLocateTrailingToken(string expressionText, int expectedColumn)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, 6, out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
        }

        // An invalid literal starts at offset zero even when harmless whitespace follows it.
        [TestCase("'multiple characters'")]
        [TestCase("'multiple characters' \t")]
        public static void ReadLineExpression_ShouldKeepLeadingErrorLocation(string expressionText)
        {
            using SourceReader source = new(new StringReader("value=" + expressionText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, 6, out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
        }

        // Replacing the continuation marker with one space must preserve all source offsets.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadLineExpression_ShouldPreserveContinuedSourceSpan(string lineBreak)
        {
            string expressionText = $"items +`{lineBreak}    other.";
            using SourceReader source = new(new StringReader("value=" + expressionText));
            Mock<IStringBuilderPool> pool = CreatePool();
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);

            ExpressionToken.ReadLineExpression(state, 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.ToFullString(), Is.EqualTo(expressionText.Replace('`', ' ')));
                    Assert.That(expression.SourceSpan!.Value.Start, Is.EqualTo(new SourceLocation(1, 7)));
                    Assert.That(expression.SourceSpan!.Value.End, Is.EqualTo(new SourceLocation(2, 11)));
                }
            );
            pool.Verify();
        }

        [Test]
        public static void ReadLineExpression_ShouldReturnBufferAfterSourceFailure()
        {
            IOException failure = new();
            Mock<TextReader> reader = CreateFailingReader("1 + `\n", failure);
            using SourceReader source = new(reader.Object, leaveOpen: true);
            Mock<IStringBuilderPool> pool = CreatePool();
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);

            IOException actual = Assert.Throws<IOException>
            (
                () => ExpressionToken.ReadLineExpression(state, 0, out _, out _)
            )!;

            Assert.That(actual, Is.SameAs(failure));
            pool.Verify();
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadLineExpression_ShouldLocateContinuedError(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"value=items +`{lineBreak}    other."));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadLineExpression(state, 6, out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
        }

        // Colons inside C# remain part of the expression; only the Pug expansion colon ends it.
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
                    Assert.That(tokenEnd, Is.EqualTo(c_prefix.Length + expressionText.Length + c_separator.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        // An apparent expansion after malformed syntax or trailing text belongs to the malformed header.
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

            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        // Missing C# tokens remain represented in the recovered block-header syntax.
        [TestCase("")]
        [TestCase("items[0")]
        [TestCase("model.: p content")]
        public static void ReadBlockExpression_ShouldRetainMalformedSyntax(string headerText)
        {
            using SourceReader source = new(new StringReader("value=" + headerText));

            ExpressionToken.ReadBlockExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            Assert.That(expression.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
        }

        [TestCase("", 7, "CS1733")]
        [TestCase("items[0", 14, "CS1003")]
        [TestCase("model.: p content", 13, "CS1001")]
        public static void ReadBlockExpression_ShouldLocateMalformedSyntax(string headerText, int expectedColumn, string expectedCode)
        {
            using SourceReader source = new(new StringReader("value=" + headerText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, 6, out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("ready next: p content", 1, 13)]
        [TestCase("ready \t next: p content", 1, 15)]
        [TestCase("ready`\n  /*note*/ next: p content", 2, 12)]
        [TestCase("ready`\r\n  /*note*/ next: p content", 2, 12)]
        [TestCase("ready`\n  /*unfinished", 2, 3)]
        [TestCase("ready`\n  #region name", 2, 3)]
        public static void ReadBlockExpression_ShouldLocateTrailingToken(string headerText, int expectedLine, int expectedColumn)
        {
            using SourceReader source = new(new StringReader("value=" + headerText));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, 6, out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
                }
            );
        }

        // Recovery consumes the malformed remainder but retains the successfully parsed prefix.
        [Test]
        public static void ReadBlockExpression_ShouldRetainValidPrefix()
        {
            using SourceReader source = new(new StringReader("value=ready next: p content"));

            ExpressionToken.ReadBlockExpression(CreateStateFor(source), 6, out CSharpSyntax<ExpressionSyntax> expression, out _);

            Assert.That(expression.ToFullString(), Is.EqualTo("ready"));
        }

        // A malformed continuation consumes an apparent expansion but not the following statement.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadBlockExpression_ShouldStopAtMalformedContinuationEnd(string lineBreak)
        {
            string input = $"value=ready &&`{lineBreak}    other.: p content";
            using SourceReader source = new(new StringReader(input + lineBreak + "next"));

            ExpressionToken.ReadBlockExpression(CreateStateFor(source), 6, out _, out int tokenEnd);

            Assert.That(tokenEnd, Is.EqualTo(input.Length));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void ReadBlockExpression_ShouldLocateContinuedError(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"value=ready &&`{lineBreak}    other.: p content"));
            LexerState state = CreateStateFor(source);

            ExpressionToken.ReadBlockExpression(state, 6, out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
        }

        // A recognized terminator makes malformed syntax recoverable as an expression token.
        [TestCase("")]
        [TestCase("  ")]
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
                    Assert.That(result, Is.True);
                    Assert.That(expression!.Syntax.GetLastToken(includeZeroWidth: true).IsMissing, Is.True);
                    Assert.That(tokenEnd, Is.EqualTo(expressionText.Length + 3));
                }
            );
        }

        [TestCase("", 1, 3, "CS1525")]
        [TestCase("model.", 1, 9, "CS1001")]
        [TestCase("items +", 1, 10, "CS1525")]
        [TestCase("  return", 1, 5, "CS1525")]
        [TestCase("/* gap */ return", 1, 13, "CS1525")]
        [TestCase("x + /** gap */ return", 1, 18, "CS1525")]
        [TestCase("`\r\n  return", 2, 3, "CS1525")]
        public static void TryReadExpression_ShouldLocateErrorBeforeTerminator(string expressionText, int expectedLine, int expectedColumn, string expectedCode)
        {
            using SourceReader source = new(new StringReader($"#{{{expressionText}}} suffix"));
            LexerState state = CreateStateFor(source);

            ExpressionToken.TryReadExpression(state, 2, '}', out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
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

        [TestCase("model.Item, next", "model.Item", false)]
        [TestCase("model.Value + other", "model.Value + other", true)]
        public static void TryReadExpression_ShouldReadValidExpression(string input, string expectedExpression, bool consumeFullText)
        {
            using SourceReader source = new(new StringReader(input));
            Mock<IStringBuilderPool> pool = new(MockBehavior.Strict);
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);

            Assert.That
            (
                ExpressionToken.TryReadExpression(state, 0, consumeFullText, out CSharpSyntax<ExpressionSyntax>? value, out int tokenEnd),
                Is.True
            );
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(value!.Syntax.ToFullString(), Is.EqualTo(expectedExpression));
                    Assert.That(tokenEnd, Is.EqualTo(expectedExpression.Length));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
            pool.VerifyNoOtherCalls();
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

        // Both modes trim the syntax, while full-text parsing still consumes trailing whitespace.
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

            Diagnostic[] errors = [.. state.Diagnostics];
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(errors.Select(static error => error.Code), Is.EqualTo(new[] { "CS1073", "CS1056" }));

                    Assert.That(errors.Select(static error => error.Location), Is.All.EqualTo(new SourceLocation(1, c_firstLine.Length - 1)));
                }
            );
        }

        [Test]
        public static void TryReadExpression_ShouldRejectTrailingTokensInFullLine()
        {
            using SourceReader source = new(new StringReader("items next"));
            LexerState state = CreateStateFor(source);

            bool result = ExpressionToken.TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Code, Is.EqualTo("CS1073"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
                }
            );
        }

        [TestCase("", 0, 1, "CS1733")]
        [TestCase(" \t", 0, 1, "CS1733")]
        [TestCase("items[0", 0, 8, "CS1003")]
        [TestCase("model.", 0, 7, "CS1001")]
        [TestCase("return", 0, 1, "CS1525")]
        [TestCase("'multiple characters'", 0, 1, "CS1012")]
        [TestCase("(items\nnext)", 0, 7, "CS1026")]
        [TestCase("value=model.", 6, 13, "CS1001")]
        [TestCase("value=return", 6, 7, "CS1525")]
        public static void TryReadExpression_ShouldRejectInvalidCSharp(string input, int start, int expectedColumn, string expectedCode)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);

            bool result = ExpressionToken.TryReadExpression(state, start, consumeFullText: false, out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        // Continued-line diagnostics must point back to the original source.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldLocateContinuedLineExpressionError(string lineBreak)
        {
            using SourceReader source = new(new StringReader("value=items +`" + lineBreak + "    other."));
            LexerState state = CreateStateFor(source);

            ExpressionToken.TryReadExpression(state, 6, consumeFullText: false, out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo("CS1001"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryReadExpression_ShouldLocateContinuedErrorBeforeTerminator(string lineBreak)
        {
            using SourceReader source = new(new StringReader("value=items +`" + lineBreak + "    other.}"));
            LexerState state = CreateStateFor(source);

            ExpressionToken.TryReadExpression(state, 6, '}', out _, out _);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo("CS1001"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 11)));
                }
            );
        }

        // The closer remains recognizable even after a malformed continued expression.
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
                    Assert.That(result, Is.True);
                    Assert.That(expression, Is.Not.Null);
                    Assert.That(tokenEnd, Is.EqualTo(input.Length));
                }
            );
        }

        [TestCase("items")]
        [TestCase("return")]
        public static void TryReadExpression_ShouldPreserveReaderPositionForLineExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            ExpressionToken.TryReadExpression(CreateStateFor(source), 0, consumeFullText: false, out _, out _);

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("items}")]
        [TestCase("items")]
        public static void TryReadExpression_ShouldPreserveReaderPositionForTerminatedExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            ExpressionToken.TryReadExpression(CreateStateFor(source), 0, '}', out _, out _);

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryReadExpression_ShouldRejectReservedKeywordBeforeTerminator()
        {
            using SourceReader source = new(new StringReader("return}"));
            LexerState state = CreateStateFor(source);

            bool result = ExpressionToken.TryReadExpression(state, 0, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int tokenEnd);

            Diagnostic error = state.Diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.False);
                    Assert.That(expression, Is.Null);
                    Assert.That(tokenEnd, Is.Zero);
                    Assert.That(state.Diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(error.Code, Is.EqualTo("CS1525"));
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
        [TestCase("\n  /* } */", '}')]
        [TestCase("\r\n  // }`\r\n  /*note*/", '}')]
        public static void TryReadExpression_ShouldReadTerminatorAfterContinuedTrivia(string trivia, char terminator)
        {
            string input = "value`" + trivia + "  " + terminator + " tail";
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

            Diagnostic error = state.Diagnostics.Single();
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

            Diagnostic error = state.Diagnostics.Single();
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

            Diagnostic error = state.Diagnostics.Single();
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
