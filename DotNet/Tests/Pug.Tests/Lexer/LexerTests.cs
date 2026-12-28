/********************************************************************************
* LexerTests.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using TestUtilities;

    [TestFixture]
    internal sealed partial class LexerTests
    {
        [TestCase("")]
        [TestCase("p Valid")]
        [TestCase("using System.Text\np Valid")]
        public static void Tokenize_ShouldEmitEosTokenWithoutErrorsForValidSource(string input)
        {
            using SourceReader source = new(new StringReader(input));
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.HasErrors, Is.False);
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                }
            );
        }

        [TestCase("  \n")]
        [TestCase("\t\n")]
        [TestCase(" \t\r\n")]
        public static void Tokenize_ShouldKeepPreambleOpenAfterWhitespaceOnlyFirstLine(string prefix)
        {
            using SourceReader source = new(new StringReader($"{prefix}doctype html"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = [.. TestLexer.Default.Tokenize(source, diagnostics)];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Is.Empty);
                    Assert.That(tokens[0], Is.TypeOf<NewlineToken>());
                    Assert.That(tokens[1], Is.TypeOf<DoctypeToken>());
                    Assert.That(tokens[1].SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 1)));
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldEmitOnlyEosForWhitespaceOnlySource()
        {
            using SourceReader source = new(new StringReader(" \t"));
            DiagnosticBag diagnostics = new();

            Token token = TestLexer.Default
                .Tokenize(source, diagnostics)
                .Single();

            Assert.That(diagnostics, Is.Empty);
            Assert.That(token, Is.TypeOf<EosToken>());
            Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 3)));
        }

        public static IEnumerable<TestCaseData> LeadingSpaceCases()
        {
            LexerMode includedPreamble = new LexerMode()
                .Include(LexerMode.Preamble);

            yield return new TestCaseData(" \n", 0, includedPreamble, typeof(NewlineToken));
            yield return new TestCaseData(" \n", 0, LexerMode.Statement, typeof(StartTextToken));
            yield return new TestCaseData("  p", 0, LexerMode.Preamble, typeof(StartTextToken));
            yield return new TestCaseData("p  \n", 1, LexerMode.Preamble, typeof(StartTextToken));
            yield return new TestCaseData("\n  \n", 1, LexerMode.Preamble, typeof(StartTextToken));
        }

        [TestCaseSource(nameof(LeadingSpaceCases))]
        public static void Tokenize_ShouldHandleLeadingSpacesByModeAndPosition(string input, int offset, LexerMode mode, Type expectedTokenType)
        {
            using SourceReader source = new(new StringReader(input));
            source.Consume(offset);

            Token first = TestLexer.Default
                .Tokenize(source, mode, new DiagnosticBag())
                .First();

            Assert.That(first, Is.TypeOf(expectedTokenType));
        }

        [TestCase("=", true)]
        [TestCase("!=", false)]
        public static void Tokenize_ShouldAcceptRenderedExpressionAfterBlockExpansion(string marker, bool mustEscape)
        {
            using SourceReader source = new(new StringReader($"div: {marker} model.Value\nspan"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();
            RenderedExpressionToken expression = tokens.OfType<RenderedExpressionToken>().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Is.Empty);
                    Assert.That(expression.Expression.ToFullString(), Is.EqualTo("model.Value"));
                    Assert.That(expression.MustEscape, Is.EqualTo(mustEscape));
                    Assert.That(tokens.OfType<TagToken>().Select(static token => token.Value), Is.EqualTo(new[] { "div", "span" }));
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldDeferErrorsUntilEnumeration()
        {
            using SourceReader source = new(new StringReader("?"));
            DiagnosticBag diagnostics = new();

            IEnumerable<Token> tokens = TestLexer.Default.Tokenize(source, diagnostics);

            Assert.That(diagnostics.Count, Is.Zero);

            _ = tokens.ToArray();

            Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
        }

        [Test]
        public static void Tokenize_ShouldReportExpectedTokenDiagnosticForUnmatchedInput()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("?"), document);
            DiagnosticBag diagnostics = new();
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize);

            _ = TestLexer.Default.Tokenize(source, mode, diagnostics).ToArray();
            Diagnostic diagnostic = diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostic.Message, Is.EqualTo(string.Format(Properties.Resources.Culture, Properties.Resources.Token_Expected, nameof(IdToken))));
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG001"));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                }
            );
        }

        // A no-match result recovers into statement mode even when the initial custom mode only accepts IDs.
        [Test]
        public static void Tokenize_ShouldResumeStatementModeAfterNoMatch()
        {
            using SourceReader source = new(new StringReader("?\np Resumed"));
            DiagnosticBag diagnostics = new();
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize);

            Token[] tokens = TestLexer.Default.Tokenize(source, mode, diagnostics).ToArray();

            Assert.That(tokens.OfType<TagToken>().Single().Value, Is.EqualTo("p"));
        }

        // Whether recovery retains the statement token type or emits an error token, both neighbors remain intact.
        [TestCase("if", typeof(ConditionToken))]
        [TestCase("include", typeof(ErrorToken))]
        [TestCase("?", typeof(ErrorToken))]
        public static void Tokenize_ShouldPreserveStatementsSurroundingInvalidInput(string invalid, Type errorType)
        {
            using SourceReader source = new(new StringReader($"p Before\n{invalid}\np After"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens.Select(static token => token.GetType()),
                        Is.EqualTo
                        (
                            new[]
                            {
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(NewlineToken),
                                errorType, typeof(NewlineToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken)
                            }
                        )
                    );
                    Assert.That(tokens.OfType<TextToken>().Select(static token => token.Value), Is.EqualTo(new[] { "Before", "After" }));
                }
            );
        }

        // Missing values point after their keywords, while unmatched input points at the bad character.
        [Test]
        public static void Tokenize_ShouldReportInvalidStatementLocationsInSourceOrder()
        {
            using SourceReader source = new(new StringReader("?\ninclude\nif"));
            DiagnosticBag diagnostics = new();

            _ = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.That
            (
                diagnostics.Select(static diagnostic => diagnostic.Location),
                Is.EqualTo(new[] { new SourceLocation(1, 1), new SourceLocation(2, 8), new SourceLocation(3, 3) })
            );
        }

        // A recognized condition retains its block even when its expression is invalid.
        [Test]
        public static void Tokenize_ShouldPreserveChildrenOfInvalidCondition()
        {
            using SourceReader source = new(new StringReader("if\n  p Child"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens.Select(static token => token.GetType()),
                        Is.EqualTo(new[] { typeof(ConditionToken), typeof(IndentToken), typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(OutdentToken), typeof(EosToken) })
                    );
                    Assert.That(tokens.OfType<TextToken>().Single().Value, Is.EqualTo("Child"));
                }
            );
        }

        // The invalid condition's child block must close before the following sibling is emitted.
        [Test]
        public static void Tokenize_ShouldResumeAfterInvalidConditionBlock()
        {
            using SourceReader source = new(new StringReader("if\n  p\nstrong"));

            Token[] tokens = TestLexer.Default.Tokenize(source, new DiagnosticBag()).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens.SkipWhile(static token => token is not OutdentToken).Select(static token => token.GetType()),
                        Is.EqualTo(new[] { typeof(OutdentToken), typeof(TagToken), typeof(EosToken) })
                    );
                    Assert.That(((TagToken) tokens[^2]).Value, Is.EqualTo("strong"));
                }
            );
        }

        [TestCase(DiagnosticSeverity.Warning)]
        [TestCase(DiagnosticSeverity.Error)]
        public static void Tokenize_ShouldCompleteWithoutChangingExistingDiagnostics(DiagnosticSeverity severity)
        {
            using SourceReader source = new(new StringReader("p Valid"));
            Diagnostic existing = new("TEST001", "Earlier diagnostic", severity);
            DiagnosticBag diagnostics = new();
            diagnostics.Add(existing);

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                    Assert.That(diagnostics, Is.EqualTo(new[] { existing }));
                }
            );
        }

        [TestCase("?")]
        [TestCase("include")]
        [TestCase("if")]
        public static void Tokenize_ShouldAppendErrorToExistingDiagnostics(string input)
        {
            using SourceReader source = new(new StringReader(input));
            Diagnostic existing = new("TEST001", "Earlier diagnostic", DiagnosticSeverity.Warning);
            DiagnosticBag diagnostics = new();
            diagnostics.Add(existing);

            _ = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Count.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(existing));
                    Assert.That(diagnostics.Last().Severity, Is.EqualTo(DiagnosticSeverity.Error));
                }
            );
        }

        // Cancel after the first token to verify that the next iteration stops without reporting an error.
        [Test]
        public static void Tokenize_ShouldThrowOperationCanceledExceptionWithoutAddingDiagnosticsWhenCanceled()
        {
            using CancellationTokenSource cancellation = new();
            using SourceReader source = new(new StringReader("p Valid"));

            DiagnosticBag diagnostics = new();
            using IEnumerator<Token> tokens = TestLexer.Default.Tokenize(source, diagnostics, cancellationToken: cancellation.Token).GetEnumerator();

            Assert.That(tokens.MoveNext(), Is.True);
            cancellation.Cancel();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => tokens.MoveNext())!;
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellation.Token));
                    Assert.That(diagnostics.Count, Is.Zero);
                }
            );
        }
    }
}
