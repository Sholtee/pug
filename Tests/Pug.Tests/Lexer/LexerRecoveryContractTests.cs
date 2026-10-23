/********************************************************************************
* LexerRecoveryContractTests.cs                                                 *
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
    internal sealed class LexerRecoveryContractTests
    {
        #region Private
        private sealed class CancellingTextReader(string input, int cancellationOffset, CancellationTokenSource cancellation) : StringReader(input)
        {
            private int _charactersRead;

            public override int Read(char[] buffer, int index, int count)
            {
                int read = base.Read(buffer, index, Math.Min(count, 1));
                _charactersRead += read;

                if (_charactersRead == cancellationOffset)
                    cancellation.Cancel();

                return read;
            }
        }
        #endregion

        [Test]
        public static void Tokenize_RecoveryShouldDeferNextStatement()
        {
            using SourceReader source = new(new StringReader("?\n  ?\n?"));
            DiagnosticBag diagnostics = new();
            using IEnumerator<Token> tokens = Lexer.Tokenize(source, diagnostics).GetEnumerator();

            Assert.That(tokens.MoveNext(), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    // Only the damaged first statement is processed before its token is yielded.
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 4)));
                    Assert.That(source.Peek(0), Is.EqualTo('\n'));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void Tokenize_RecoveryShouldKeepNestedContentOpaque()
        {
            SourceDocument document = new("Recovery.pug");
            using SourceReader source = new(new StringReader("?\n  if (\n    each invalid\n  #{broken\n\np Valid"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.OfType<ErrorToken>().Single().SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(1, 1), new SourceLocation(5, 1))));
                    // Invalid nested statements belong to the outer error, without their own tokens or diagnostics.
                    Assert.That(tokens.Where(token => token.SourceSpan.Start.Line is >= 2 and <= 4), Is.Empty);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }

        [TestCase("if", typeof(IfToken))]
        [TestCase("if items[0", typeof(IfToken))]
        [TestCase("unless", typeof(UnlessToken))]
        [TestCase("unless items[0", typeof(UnlessToken))]
        [TestCase("else if", typeof(ElseIfToken))]
        [TestCase("else if items[0", typeof(ElseIfToken))]
        [TestCase("case", typeof(CaseToken))]
        [TestCase("case items[0", typeof(CaseToken))]
        [TestCase("when", typeof(WhenToken))]
        [TestCase("when items[0", typeof(WhenToken))]
        [TestCase("while", typeof(WhileToken))]
        [TestCase("while items[0", typeof(WhileToken))]
        [TestCase("each (Item item) in", typeof(EachToken))]
        [TestCase("each (Item item) in items[0", typeof(EachToken))]
        public static void Tokenize_ShouldRetainInvalidExpressionTokens(string statement, Type expectedType)
        {
            using SourceReader source = new(new StringReader(statement + "\np Valid"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens[0], Is.TypeOf(expectedType));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    // A recognizable statement keeps its typed token instead of becoming a recovery token.
                    Assert.That(tokens.OfType<ErrorToken>(), Is.Empty);
                    Assert.That
                    (
                        tokens.Skip(1).Select(static token => token.GetType()),
                        Is.EqualTo(new[] { typeof(NewlineToken), typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken) })
                    );
                    Assert.That(tokens.OfType<TextToken>().Single().Value, Is.EqualTo("Valid"));
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldCollectDiagnosticsAcrossRecognizedAndRecoveredStatements()
        {
            SourceDocument document = new("Recovery.pug");
            using SourceReader source = new(new StringReader("if\n?\nif"), document);
            DiagnosticBag diagnostics = new();

            _ = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 1, 2, 3 }));
                    Assert.That(diagnostics.All(diagnostic => ReferenceEquals(diagnostic.Document, document)), Is.True);
                    Assert.That(diagnostics.All(diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Lexer), Is.True);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(3));
                }
            );
        }

        // Pipeless text has consumed its first content line when indentation fails; comments and code
        // discover the same failure through lookahead. Recovery must preserve the following sibling.
        [TestCase("p.", 3)]
        [TestCase("// comment", 2)]
        [TestCase("//- comment", 2)]
        [TestCase("-", 2)]
        public static void Tokenize_ShouldResumeAfterInvalidMultilineIndentation(string statement, int errorLine)
        {
            SourceDocument document = new("Recovery.pug");
            using SourceReader source = new(new StringReader($"section\n  {statement}\n    first\n   \tbroken\n  p After\n?\np Tail"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        tokens.OfType<ErrorToken>().Select(static token => token.SourceSpan),
                        Is.EqualTo
                        (
                            new[]
                            {
                                new SourceSpan(document, new SourceLocation(errorLine, 3), new SourceLocation(4, 11)),
                                new SourceSpan(document, new SourceLocation(6, 1), new SourceLocation(6, 2))
                            }
                        )
                    );
                    Assert.That
                    (
                        tokens.SkipWhile(static token => token is not ErrorToken).Select(static token => token.GetType()),
                        Is.EqualTo
                        (
                            new[]
                            {
                                typeof(ErrorToken), typeof(NewlineToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(OutdentToken),
                                typeof(ErrorToken), typeof(NewlineToken),
                                typeof(TagToken), typeof(StartTextToken), typeof(TextToken), typeof(EosToken)
                            }
                        )
                    );
                    Assert.That(tokens.OfType<TextToken>().Select(static token => token.Value), Is.EqualTo(new[] { "After", "Tail" }));
                    Assert.That(tokens.OfType<IndentToken>().Select(static token => token.Width), Is.EqualTo(new[] { 2 }));
                    Assert.That(tokens.OfType<OutdentToken>().Select(static token => token.Width), Is.EqualTo(new[] { 0 }));
                    Assert.That
                    (
                        diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo(new[] { new SourceLocation(4, 4), new SourceLocation(6, 1) })
                    );
                    Assert.That(diagnostics.All(diagnostic => ReferenceEquals(diagnostic.Document, document)), Is.True);
                    Assert.That(diagnostics.All(static diagnostic => diagnostic.Origin is SourceDiagnosticOrigin.Lexer), Is.True);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(2));
                }
            );
        }

        [Test]
        public static void Tokenize_CancelledRecoveryShouldThrowBeforeYielding()
        {
            using CancellationTokenSource cancellation = new();
            using SourceReader source = new(new CancellingTextReader("?\n  damaged\np Valid", 5, cancellation));
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize);
            using IEnumerator<Token> tokens = Lexer.Tokenize(source, mode, new DiagnosticBag(), cancellationToken: cancellation.Token).GetEnumerator();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => tokens.MoveNext())!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellation.Token));
                    // Cancellation occurs while inspecting indentation; the damaged nested line remains unread.
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
                }
            );
        }
    }
}
