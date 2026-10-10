/********************************************************************************
* TokenTests.Error.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Threading;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class ErrorTokenTests : TokenTest
    {
        [TestCase("\n", 0, true)]
        [TestCase("\n", 2, true)]
        [TestCase("\n", 4, true)]
        [TestCase("\n", 1, false)]
        [TestCase("\n", 3, false)]
        [TestCase("\r\n", 0, true)]
        [TestCase("\r\n", 2, true)]
        [TestCase("\r\n", 4, true)]
        [TestCase("\r\n", 1, false)]
        [TestCase("\r\n", 3, false)]
        public static void RecoverToStatementBoundary_ShouldResumeOnlyAtKnownSiblingOrAncestor(string lineBreak, int candidateIndent, bool knownIndent)
        {
            string candidate = new string(' ', candidateIndent) + "candidate";
            using SourceReader source = new(new StringReader($"bad{lineBreak}{candidate}{lineBreak}next"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.IndentCharacter = ' ';

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 4, 0, default);

            SourceLocation expectedEnd = knownIndent ? new(1, 4) : new(2, candidate.Length + 1);
            string expectedRemaining = knownIndent ? $"{lineBreak}{candidate}{lineBreak}next" : $"{lineBreak}next";
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), expectedEnd)));
                    Assert.That(source.ReadToEnd(), Is.EqualTo(expectedRemaining));
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(4));
                    Assert.That(state.Indentation.NextIndent, Is.EqualTo(2));
                }
            );
        }

        [TestCase(' ', "\t\t", false)]
        [TestCase(' ', " \t", false)]
        [TestCase('\t', "  ", false)]
        [TestCase('\t', "\t ", false)]
        [TestCase(null, " \t", false)]
        [TestCase(null, "\t ", false)]
        [TestCase(null, "  ", true)]
        [TestCase(null, "\t\t", true)]
        public static void RecoverToStatementBoundary_ShouldResumeOnlyAtConsistentIndentation(char? indentCharacter, string candidateIndentation, bool consistent)
        {
            string candidate = candidateIndentation + "candidate";
            using SourceReader source = new(new StringReader($"bad\n{candidate}\nnext"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.IndentCharacter = indentCharacter;

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 2, 0, default);

            SourceLocation expectedEnd = consistent ? new(1, 4) : new(2, candidate.Length + 1);
            string expectedRemaining = consistent ? $"\n{candidate}\nnext" : "\nnext";
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), expectedEnd)));
                    Assert.That(source.ReadToEnd(), Is.EqualTo(expectedRemaining));
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(indentCharacter));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void RecoverToStatementBoundary_ShouldIncludeBlankAndDeeperLinesInDamagedRegion(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"bad{lineBreak}  {lineBreak}    nested{lineBreak}  next"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.IndentCharacter = ' ';

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 2, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), new SourceLocation(3, 11))));
                    Assert.That(source.ReadToEnd(), Is.EqualTo($"{lineBreak}  next"));
                }
            );
        }

        [TestCase("\n", "`", true)]
        [TestCase("\r\n", "`", true)]
        [TestCase("\n", "` ", false)]
        [TestCase("\r\n", "` ", false)]
        public static void RecoverToStatementBoundary_ShouldIncludeContinuationOnlyForATrailingBacktick(string lineBreak, string suffix, bool continued)
        {
            using SourceReader source = new(new StringReader($"bad{suffix}{lineBreak}continued{lineBreak}next"));
            LexerState state = CreateStateFor(source);

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 0, 0, default);

            SourceLocation expectedEnd = continued ? new(2, 10) : new(1, 4 + suffix.Length);
            string expectedRemaining = continued ? $"{lineBreak}next" : $"{lineBreak}continued{lineBreak}next";
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), expectedEnd)));
                    Assert.That(source.ReadToEnd(), Is.EqualTo(expectedRemaining));
                }
            );
        }

        [TestCase("\r")]
        [TestCase("\r\r")]
        public static void RecoverToStatementBoundary_ShouldProgressPastUnsupportedCarriageReturns(string carriageReturns)
        {
            using SourceReader source = new(new StringReader($"bad{carriageReturns}lost\nnext"));

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), source.Location, 0, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token.SourceSpan,
                        Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), new SourceLocation(1, 8 + carriageReturns.Length)))
                    );
                    Assert.That(source.ReadToEnd(), Is.EqualTo("\nnext"));
                }
            );
        }

        [TestCase("", 1, 1)]
        [TestCase("bad", 1, 4)]
        [TestCase("bad\n", 2, 1)]
        [TestCase("bad\r\n\t", 2, 2)]
        [TestCase("bad\r", 1, 5)]
        public static void RecoverToStatementBoundary_ShouldSpanThroughEndOfSourceWhenNoBoundaryRemains(string input, int endLine, int endColumn)
        {
            using SourceReader source = new(new StringReader(input));
            LexerState state = CreateStateFor(source);
            SourceDiagnostic error = new("Recovery error", SourceDiagnosticSeverity.Error);
            state.Diagnostics.Add(error);

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 0, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), new SourceLocation(endLine, endColumn))));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                    Assert.That(token.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(token.Diagnostics[0], Is.SameAs(error));
                    Assert.That(token.HasErrors, Is.True);
                }
            );
        }

        [Test]
        public static void RecoverToStatementBoundary_ShouldHonorCancellationBeforeConsumingSource()
        {
            using SourceReader source = new(new StringReader("bad\nnext"));
            using CancellationTokenSource cancellation = new();
            LexerState state = CreateStateFor(source);
            SourceLocation start = source.Location;
            cancellation.Cancel();

            OperationCanceledException error = Assert.Throws<OperationCanceledException>
            (
                () => ErrorToken.RecoverToStatementBoundary(state, start, 0, 0, cancellation.Token)
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.CancellationToken, Is.EqualTo(cancellation.Token));
                    Assert.That(source.Location, Is.EqualTo(start));
                    Assert.That(source.ReadToEnd(), Is.EqualTo("bad\nnext"));
                    Assert.That(state.Diagnostics.Count, Is.Zero);
                }
            );
        }

        [Test]
        public static void RecoverToStatementBoundary_ShouldPreserveAttemptStartAndOnlyItsDiagnosticSlice()
        {
            SourceDocument document = new("template", "template.pug");
            using SourceReader source = new(new StringReader("prefix bad\nnext"), document);
            LexerState state = CreateStateFor(source);
            SourceDiagnostic
                prior = new("Earlier diagnostic", SourceDiagnosticSeverity.Error),
                first = new("Attempt warning", SourceDiagnosticSeverity.Warning),
                second = new("Attempt error", SourceDiagnosticSeverity.Error),
                later = new("Later diagnostic", SourceDiagnosticSeverity.Error);
            state.Diagnostics.Add(prior);
            int diagnosticStart = state.Diagnostics.Count;
            source.Consume(7);
            SourceLocation errorStart = source.Location;
            source.Consume(2);
            state.Diagnostics.Add(first);
            state.Diagnostics.Add(second);

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, errorStart, 0, diagnosticStart, default);
            state.Diagnostics.Add(later);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(1, 8), new SourceLocation(1, 11))));
                    Assert.That(token.SourceSpan.Document, Is.SameAs(document));
                    Assert.That(token.Diagnostics, Has.Count.EqualTo(2));
                    Assert.That(token.Diagnostics[0], Is.SameAs(first));
                    Assert.That(token.Diagnostics[1], Is.SameAs(second));
                    Assert.That(token.HasErrors, Is.True);
                    Assert.That(state.Diagnostics.Count, Is.EqualTo(4));
                }
            );
        }

        [Test]
        public static void WriteTo_ShouldWriteVisibleErrorMarker()
        {
            using StringWriter output = new();

            new ErrorToken { SourceSpan = default }.WriteTo(new TokenWriter(output));

            Assert.That(output.ToString(), Is.EqualTo("__ERROR__"));
        }
    }
}
