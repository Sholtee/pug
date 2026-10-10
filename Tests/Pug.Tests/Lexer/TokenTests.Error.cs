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
        public static void Recover_ShouldResumeAtKnownLevels(string lineBreak, int candidateIndent, bool knownIndent)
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
                    // Layout tokenization must receive the line break before the next statement.
                    Assert.That(source.ReadToEnd(), Is.EqualTo(expectedRemaining));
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
        public static void Recover_ShouldRequireConsistentIndentation(char? indentCharacter, string candidateIndentation, bool consistent)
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
                }
            );
        }

        [TestCase("\n", "")]
        [TestCase("\n", "  ")]
        [TestCase("\r\n", "")]
        [TestCase("\r\n", "  ")]
        public static void Recover_ShouldIncludeBlankLines(string lineBreak, string blankLine)
        {
            using SourceReader source = new(new StringReader($"bad{lineBreak}{blankLine}{lineBreak}next"));

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), source.Location, 0, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, blankLine.Length + 1)));
                    Assert.That(source.ReadToEnd(), Is.EqualTo($"{lineBreak}next"));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void Recover_ShouldIncludeDeeperLines(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"bad{lineBreak}    nested{lineBreak}  next"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.IndentCharacter = ' ';

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 2, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    // Even a known indentation level is nested content when it exceeds the recovery level.
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, 11)));
                    Assert.That(source.ReadToEnd(), Is.EqualTo($"{lineBreak}  next"));
                }
            );
        }

        [TestCase(null)]
        [TestCase(' ')]
        public static void Recover_ShouldPreserveIndentation(char? indentCharacter)
        {
            using SourceReader source = new(new StringReader("bad\n  next"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.IndentCharacter = indentCharacter;

            ErrorToken.RecoverToStatementBoundary(state, source.Location, 4, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    // Recovery leaves stack updates and indentation-style selection to layout tokenization.
                    Assert.That(state.Indentation.CurrentIndent, Is.EqualTo(4));
                    Assert.That(state.Indentation.NextIndent, Is.EqualTo(2));
                    Assert.That(state.Indentation.IndentCharacter, Is.EqualTo(indentCharacter));
                }
            );
        }

        [TestCase("\n", "`", true)]
        [TestCase("\r\n", "`", true)]
        [TestCase("\n", "` ", false)]
        [TestCase("\r\n", "` ", false)]
        public static void Recover_ShouldHonorTrailingBackticks(string lineBreak, string suffix, bool continued)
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
                    Assert.That(token.SourceSpan.End, Is.EqualTo(expectedEnd));
                    Assert.That(source.ReadToEnd(), Is.EqualTo(expectedRemaining));
                }
            );
        }

        [TestCase("\r")]
        [TestCase("\r\r")]
        public static void Recover_ShouldSkipLoneCarriageReturns(string carriageReturns)
        {
            using SourceReader source = new(new StringReader($"bad{carriageReturns}lost\nnext"));

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), source.Location, 0, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    // Unsupported lone carriage returns advance the column, not the line.
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, 8 + carriageReturns.Length)));
                    Assert.That(source.ReadToEnd(), Is.EqualTo("\nnext"));
                }
            );
        }

        [TestCase("", 1, 1)]
        [TestCase("bad", 1, 4)]
        [TestCase("bad\n", 2, 1)]
        [TestCase("bad\r\n\t", 2, 2)]
        [TestCase("bad\r", 1, 5)]
        public static void Recover_ShouldReachEndOfSource(string input, int endLine, int endColumn)
        {
            using SourceReader source = new(new StringReader(input));

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), source.Location, 0, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), new SourceLocation(endLine, endColumn))));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [Test]
        public static void Recover_ShouldCancelBeforeConsumingSource()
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
                }
            );
        }

        [Test]
        public static void Recover_ShouldPreserveAttemptStart()
        {
            SourceDocument document = new("template", "template.pug");
            using SourceReader source = new(new StringReader("prefix bad\nnext"), document);
            source.Consume(7);
            SourceLocation errorStart = source.Location;
            source.Consume(2);

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), errorStart, 0, 0, default);

            // A failed tokenizer may already have consumed part of the damaged statement.
            Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(1, 8), new SourceLocation(1, 11))));
        }

        [Test]
        public static void Recover_ShouldSnapshotAttemptDiagnostics()
        {
            using SourceReader source = new(new StringReader("bad"));
            LexerState state = CreateStateFor(source);
            SourceDiagnostic
                prior = new("Earlier diagnostic", SourceDiagnosticSeverity.Error),
                first = new("Attempt warning", SourceDiagnosticSeverity.Warning),
                second = new("Attempt error", SourceDiagnosticSeverity.Error),
                later = new("Later diagnostic", SourceDiagnosticSeverity.Error);
            state.Diagnostics.Add(prior);
            int diagnosticStart = state.Diagnostics.Count;
            state.Diagnostics.Add(first);
            state.Diagnostics.Add(second);

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 0, diagnosticStart, default);
            state.Diagnostics.Add(later);

            // Earlier and later diagnostics must not leak into this attempt's ordered snapshot.
            Assert.That
            (
                token.Diagnostics,
                Is.EqualTo(new[] { first, second }).Using<SourceDiagnostic>((actual, expected) => ReferenceEquals(actual, expected))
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
