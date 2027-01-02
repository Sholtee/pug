/********************************************************************************
* TokenTests.Error.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
        // A candidate line is a boundary only at an established sibling or ancestor indentation level.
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
        public static void RecoverToStatementBoundary_ShouldStopOnlyAtKnownIndentationLevel(string lineBreak, int candidateIndent, bool knownIndent)
        {
            string candidate = new string(' ', candidateIndent) + "candidate";
            using SourceReader source = new(new StringReader($"bad{lineBreak}{candidate}{lineBreak}next"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.IndentCharacter = ' ';

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 4, default);

            SourceLocation expectedEnd = knownIndent ? new SourceLocation(1, 4) : new SourceLocation(2, candidate.Length + 1);
            string expectedRemaining = knownIndent ? $"{lineBreak}{candidate}{lineBreak}next" : $"{lineBreak}next";
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), expectedEnd)));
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
        public static void RecoverToStatementBoundary_ShouldStopOnlyWhenIndentationStyleIsConsistent(char? indentCharacter, string candidateIndentation, bool consistent)
        {
            string candidate = candidateIndentation + "candidate";
            using SourceReader source = new(new StringReader($"bad\n{candidate}\nnext"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.IndentCharacter = indentCharacter;

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 2, default);

            SourceLocation expectedEnd = consistent ? new SourceLocation(1, 4) : new SourceLocation(2, candidate.Length + 1);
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
        public static void RecoverToStatementBoundary_ShouldIncludeBlankLinesInRecoveredRegion(string lineBreak, string blankLine)
        {
            using SourceReader source = new(new StringReader($"bad{lineBreak}{blankLine}{lineBreak}next"));

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), source.Location, 0, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, blankLine.Length + 1)));
                    Assert.That(source.ReadToEnd(), Is.EqualTo($"{lineBreak}next"));
                }
            );
        }

        // An established indentation level is still nested content when it exceeds the recovery level.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void RecoverToStatementBoundary_ShouldIncludeDeeperKnownIndentationInRecoveredRegion(string lineBreak)
        {
            using SourceReader source = new(new StringReader($"bad{lineBreak}    nested{lineBreak}  next"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.IndentCharacter = ' ';

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 2, default);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, 11)));
                    Assert.That(source.ReadToEnd(), Is.EqualTo($"{lineBreak}  next"));
                }
            );
        }

        // Recovery observes indentation state but leaves its mutation to subsequent layout tokenization.
        [TestCase(null)]
        [TestCase(' ')]
        public static void RecoverToStatementBoundary_ShouldPreserveExistingIndentationState(char? indentCharacter)
        {
            using SourceReader source = new(new StringReader("bad\n  next"));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);
            state.Indentation.PushIndent(4);
            state.Indentation.IndentCharacter = indentCharacter;

            ErrorToken.RecoverToStatementBoundary(state, source.Location, 4, default);

            Assert.Multiple
            (
                () =>
                {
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
        public static void RecoverToStatementBoundary_ShouldContinueOnlyForTrailingBacktick(string lineBreak, string suffix, bool continued)
        {
            using SourceReader source = new(new StringReader($"bad{suffix}{lineBreak}continued{lineBreak}next"));
            LexerState state = CreateStateFor(source);

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(state, source.Location, 0, default);

            SourceLocation expectedEnd = continued ? new SourceLocation(2, 10) : new SourceLocation(1, 4 + suffix.Length);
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

        // Unsupported lone carriage returns advance the source column without establishing a line boundary.
        [TestCase("\r")]
        [TestCase("\r\r")]
        public static void RecoverToStatementBoundary_ShouldAdvanceColumnPastLoneCarriageReturns(string carriageReturns)
        {
            using SourceReader source = new(new StringReader($"bad{carriageReturns}lost\nnext"));

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), source.Location, 0, default);

            Assert.Multiple
            (
                () =>
                {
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
        public static void RecoverToStatementBoundary_ShouldEndRecoveredRegionAtEndOfSource(string input, int endLine, int endColumn)
        {
            using SourceReader source = new(new StringReader(input));

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), source.Location, 0, default);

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
        public static void RecoverToStatementBoundary_ShouldThrowForPreCanceledTokenBeforeConsumingSource()
        {
            using SourceReader source = new(new StringReader("bad\nnext"));
            using CancellationTokenSource cancellation = new();
            LexerState state = CreateStateFor(source);
            SourceLocation start = source.Location;
            cancellation.Cancel();

            OperationCanceledException error = Assert.Throws<OperationCanceledException>
            (
                () => ErrorToken.RecoverToStatementBoundary(state, start, 0, cancellation.Token)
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

        // A failed tokenizer may consume part of a damaged statement after saving the attempt start.
        [Test]
        public static void RecoverToStatementBoundary_ShouldPreserveOriginalAttemptStart()
        {
            SourceDocument document = new("template", "template.pug");
            using SourceReader source = new(new StringReader("prefix bad\nnext"), document);
            source.Consume(7);
            SourceLocation errorStart = source.Location;
            source.Consume(2);

            ErrorToken token = ErrorToken.RecoverToStatementBoundary(CreateStateFor(source), errorStart, 0, default);

            Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(document, new SourceLocation(1, 8), new SourceLocation(1, 11))));
        }

        [Test]
        public static void WriteTo_ShouldWriteVisibleErrorMarker()
        {
            Assert.That(TokenWriter.Stringify(new ErrorToken { SourceSpan = default }), Is.EqualTo("__ERROR__\n"));
        }
    }
}
