/********************************************************************************
* LexerTests.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed partial class LexerTests
    {
        [TestCase("")]
        [TestCase("p Valid")]
        [TestCase("using System.Text\np Valid")]
        public static void Tokenize_ValidSourceShouldEmitEos(string input)
        {
            using SourceReader source = new(new StringReader(input));
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.HasErrors, Is.False);
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldDeferErrorsUntilEnumeration()
        {
            using SourceReader source = new(new StringReader("?"));
            DiagnosticBag diagnostics = new();

            IEnumerable<Token> tokens = Lexer.Tokenize(source, diagnostics);

            Assert.That(diagnostics.Count, Is.Zero);

            Token[] enumerated = tokens.ToArray();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(enumerated.Select(static token => token.GetType()), Is.EqualTo(new[] { typeof(ErrorToken), typeof(EosToken) }));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void Tokenize_UnmatchedInputShouldReportExpectedToken()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("?"), document);
            DiagnosticBag diagnostics = new();
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize);

            Token[] tokens = Lexer.Tokenize(source, mode, diagnostics).ToArray();
            SourceDiagnostic diagnostic = diagnostics.ToReadOnlyList().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Select(static token => token.GetType()), Is.EqualTo(new[] { typeof(ErrorToken), typeof(EosToken) }));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Message, Is.EqualTo(string.Format(Properties.Resources.Culture, Properties.Resources.Token_Expected, nameof(IdToken))));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                }
            );
        }

        [Test]
        public static void Tokenize_UnmatchedInputShouldResumeInStatementMode()
        {
            using SourceReader source = new(new StringReader("?\np Resumed"));
            DiagnosticBag diagnostics = new();
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize);

            Token[] tokens = Lexer.Tokenize(source, mode, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens.Select(static token => token.GetType()),
                        Is.EqualTo(new[] { typeof(ErrorToken), typeof(NewlineToken), typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken) })
                    );
                    Assert.That(tokens.OfType<TextToken>().Single().Value, Is.EqualTo("Resumed"));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void Tokenize_RecognizedInvalidExpressionShouldPreserveEarlierAndLaterTokens()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("p Before\nif\np After"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();
            SourceDiagnostic diagnostic = diagnostics.ToReadOnlyList().Single();
            IfToken condition = tokens.OfType<IfToken>().Single();
            string[] expectedText = ["Before", "After"];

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
                                typeof(IfToken), typeof(NewlineToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken)
                            }
                        )
                    );
                    Assert.That(tokens.OfType<TextToken>().Select(static token => token.Value), Is.EqualTo(expectedText));
                    Assert.That(condition.HasErrors, Is.True);
                    Assert.That(condition.Expression.Syntax.IsMissing, Is.True);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(diagnostic.Message, Is.EqualTo(Properties.Resources.ValueToken_InvalidExpression));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                }
            );
        }

        [Test]
        public static void Tokenize_RuleErrorShouldRecoverAndPreserveEarlierAndLaterTokens()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("p Before\ninclude\np After"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();
            SourceDiagnostic diagnostic = diagnostics.ToReadOnlyList().Single();
            string[] expectedText = ["Before", "After"];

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
                                typeof(ErrorToken), typeof(NewlineToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken)
                            }
                        )
                    );
                    Assert.That(tokens.OfType<TextToken>().Select(static token => token.Value), Is.EqualTo(expectedText));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(diagnostic.Message, Is.EqualTo(string.Format(Properties.Resources.Culture, Properties.Resources.KeywordValueToken_MissingValue, "include")));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(2, 8)));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                }
            );
        }

        [Test]
        public static void Tokenize_IndependentErrorsShouldAccumulateAndComplete()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("?\ninclude\nif\np Valid"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens.Where(static token => token.HasErrors).Select(static token => token.GetType()),
                        Is.EqualTo(new[] { typeof(ErrorToken), typeof(ErrorToken), typeof(IfToken) })
                    );
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(3));
                    Assert.That
                    (
                        diagnostics.ToReadOnlyList().Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo(new[] { new SourceLocation(1, 1), new SourceLocation(2, 8), new SourceLocation(3, 3) })
                    );
                    Assert.That(tokens.OfType<TextToken>().Single().Value, Is.EqualTo("Valid"));
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                }
            );
        }

        [Test]
        public static void Tokenize_RecognizedInvalidConditionShouldPreserveItsNestedStatements()
        {
            using SourceReader source = new(new StringReader("if\n  p Child\np Sibling"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();
            string[] expectedText = ["Child", "Sibling"];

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
                                typeof(IfToken), typeof(IndentToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(OutdentToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken)
                            }
                        )
                    );
                    Assert.That(tokens.OfType<TextToken>().Select(static token => token.Value), Is.EqualTo(expectedText));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(tokens[0].HasErrors, Is.True);
                }
            );
        }

        [TestCase(SourceDiagnosticSeverity.Warning)]
        [TestCase(SourceDiagnosticSeverity.Error)]
        public static void Tokenize_ExistingDiagnosticsShouldAllowCompletion(SourceDiagnosticSeverity severity)
        {
            using SourceReader source = new(new StringReader("p Valid"));
            SourceDiagnostic existing = new("Earlier diagnostic", severity);
            DiagnosticBag diagnostics = new();
            diagnostics.Add(existing);

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Last(), Is.TypeOf<EosToken>());
                    Assert.That(diagnostics.ToReadOnlyList(), Is.EqualTo(new[] { existing }));
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldAppendErrors()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("if"), document);
            SourceDiagnostic existing = new("Earlier diagnostic", SourceDiagnosticSeverity.Warning);
            DiagnosticBag diagnostics = new();
            diagnostics.Add(existing);

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();
            IReadOnlyList<SourceDiagnostic> reported = diagnostics.ToReadOnlyList();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Select(static token => token.GetType()), Is.EqualTo(new[] { typeof(IfToken), typeof(EosToken) }));
                    Assert.That(reported, Has.Count.EqualTo(2));
                    Assert.That(reported[0], Is.SameAs(existing));
                    Assert.That(reported[1].Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(reported[1].Document, Is.SameAs(document));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void Tokenize_CancellationShouldThrowWithoutDiagnostics()
        {
            using CancellationTokenSource cancellation = new();
            using SourceReader source = new(new StringReader("p Valid"));

            DiagnosticBag diagnostics = new();
            using IEnumerator<Token> tokens = Lexer.Tokenize(source, diagnostics, cancellationToken: cancellation.Token).GetEnumerator();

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
