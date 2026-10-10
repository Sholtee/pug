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
            SourceDocument document = new("Recovery.pug");
            using SourceReader source = new(new StringReader("?\n  ?\n?"), document);
            DiagnosticBag diagnostics = new();
            using IEnumerator<Token> tokens = Lexer.Tokenize(source, diagnostics).GetEnumerator();

            Assert.That(tokens.MoveNext(), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.Current, Is.TypeOf<ErrorToken>());
                    Assert.That(tokens.Current.SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(1, 1), new SourceLocation(2, 4))));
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
            using SourceReader source = new(new StringReader("?\n  if (\n    each invalid\n  #{broken\n\np Valid\n?"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();
            ErrorToken[] errors = tokens.OfType<ErrorToken>().ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(errors, Has.Length.EqualTo(2));
                    Assert.That(errors[0].SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(1, 1), new SourceLocation(5, 1))));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(2));
                    // Recovery must keep the damaged nested content on lines 2-4 within the first error span
                    // without emitting separate tokens for those lines.
                    Assert.That(tokens.Where(token => token.SourceSpan.Start.Line is >= 2 and <= 4), Is.Empty);
                    Assert.That(tokens.OfType<TagToken>().Select(token => token.Value), Is.EqualTo(new string[] { "p" }));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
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
                    Assert.That(tokens[0].HasErrors, Is.True);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(tokens.OfType<ErrorToken>(), Is.Empty);
                    Assert.That(tokens.OfType<TagToken>().Select(token => token.Value), Is.EqualTo(new string[] { "p" }));
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                }
            );
        }

        [Test]
        public static void Tokenize_ErrorsShouldShareOrderedDiagnostics()
        {
            SourceDocument document = new("Recovery.pug");
            using SourceReader source = new(new StringReader("if\n?\nif\np Valid"), document);
            DiagnosticBag diagnostics = new();

            Token[] tokens = Lexer.Tokenize(source, diagnostics).ToArray();
            SourceDiagnostic[] tokenDiagnostics = tokens.SelectMany(token => token.Diagnostics).ToArray();
            IReadOnlyList<SourceDiagnostic> reported = diagnostics.ToReadOnlyList();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens.OfType<IfToken>().Count(), Is.EqualTo(2));
                    Assert.That(tokens.OfType<ErrorToken>().Count(), Is.EqualTo(1));
                    Assert.That(tokens.Count(token => token.HasErrors), Is.EqualTo(3));
                    Assert.That(reported, Has.Count.EqualTo(tokenDiagnostics.Length));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(tokenDiagnostics.Length));

                    for (int index = 0; index < tokenDiagnostics.Length; index++)
                    {
                        Assert.That(tokenDiagnostics[index], Is.SameAs(reported[index]));
                        Assert.That(tokenDiagnostics[index].Document, Is.SameAs(document));
                    }

                    Assert.That(tokens.OfType<TagToken>().Single().Diagnostics, Is.Empty);
                    Assert.That(tokens[^1], Is.TypeOf<EosToken>());
                }
            );
        }

        [TestCase("?", typeof(ErrorToken))]
        [TestCase("if", typeof(IfToken))]
        public static void Tokenize_YieldedDiagnosticsShouldRemainStable(string firstStatement, Type expectedType)
        {
            // Later errors force the shared diagnostic buffer to grow after the first token is yielded.
            string input = firstStatement + "\n" + string.Join("\n", Enumerable.Repeat("?", 12)) + "\np Valid";
            using SourceReader source = new(new StringReader(input));
            DiagnosticBag diagnostics = new();
            using IEnumerator<Token> tokens = Lexer.Tokenize(source, diagnostics).GetEnumerator();

            Assert.That(tokens.MoveNext(), Is.True);
            Token first = tokens.Current;
            SourceDiagnostic[] snapshot = first.Diagnostics.ToArray();

            Assert.That(first, Is.TypeOf(expectedType));
            Assert.That(snapshot, Is.Not.Empty);

            while (tokens.MoveNext()) { }

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(snapshot.Length + 12));
                    Assert.That(first.Diagnostics, Is.EqualTo(snapshot).Using<SourceDiagnostic>((actual, expected) => ReferenceEquals(actual, expected)));
                }
            );
        }

        [Test]
        public static void Tokenize_CancelledRecoveryShouldThrowBeforeYielding()
        {
            using CancellationTokenSource cancellation = new();
            using SourceReader source = new(new CancellingTextReader("?\n  damaged\np Valid", 5, cancellation));
            DiagnosticBag diagnostics = new();
            LexerMode mode = new LexerMode().Register<IdToken>(IdToken.TryTokenize);
            using IEnumerator<Token> tokens = Lexer.Tokenize(source, mode, diagnostics, cancellationToken: cancellation.Token).GetEnumerator();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => tokens.MoveNext())!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellation.Token));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(diagnostics.Count, Is.EqualTo(1));
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                }
            );
        }
    }
}
