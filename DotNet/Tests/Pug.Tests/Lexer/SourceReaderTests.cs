/********************************************************************************
* SourceReaderTests.cs                                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Text;

using Moq;
using Moq.Protected;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class SourceReaderTests
    {
        #region Private
        private static readonly char[] s_spaces = [' ', '\t'];

        private static void AssertRead(ReadOnlySpan<char> actual, string expected) =>
            Assert.That(actual.ToString(), Is.EqualTo(expected));

        private static Mock<TextReader> CreateTextReader(string source, int maxReadLength = int.MaxValue)
        {
            int position = 0;
            Mock<TextReader> result = new() { CallBase = true };
            result
                .Setup(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()))
                .Returns
                (
                    (char[] buffer, int index, int count) =>
                    {
                        int remainingChars = source.Length - position;

                        if (remainingChars == 0)
                            return 0;

                        int readChars = Math.Min(Math.Min(count, maxReadLength), remainingChars);

                        source.CopyTo(position, buffer, index, readChars);
                        position += readChars;

                        return readChars;
                    }
                );
            return result;
        }
        #endregion

        [Test]
        public static void Document_ShouldExposeProvidedDocument()
        {
            SourceDocument document = new("template.pug", "templates/template.pug");
            using SourceReader input = new(new StringReader(string.Empty), document);

            Assert.That(input.Document, Is.SameAs(document));
        }

        [TestCase(false, true, TestName = "Dispose_ShouldDisposeOwnedSource")]
        [TestCase(true, false, TestName = "Dispose_ShouldKeepOpenSource")]
        public static void Dispose_ShouldHonorSourceOwnership(bool leaveOpen, bool shouldDispose)
        {
            Mock<TextReader> source = new();
            SourceReader input = new(source.Object, leaveOpen: leaveOpen);

            input.Dispose();

            source.Protected().Verify("Dispose", shouldDispose ? Times.Once() : Times.Never(), true, true);
        }

        [Test]
        public static void Read_ShouldReturnLookaheadWithoutConsuming()
        {
            using SourceReader input = new(new StringReader("abcdef"));

            AssertRead(input.Read(0, 3), "abc");
            AssertRead(input.Read(1, 3), "bcd");
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void Read_ShouldUseBlockRead()
        {
            Mock<TextReader> source = CreateTextReader("abcdef");
            using SourceReader input = new(source.Object);

            _ = input.Read(0, 3);

            source.Verify(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()), Times.Once);
            source.Verify(static reader => reader.Read(), Times.Never);
        }

        [Test]
        public static void Read_ShouldNotExposeUnusedCapacityPastEndOfSource()
        {
            using SourceReader input = new(new StringReader("abc"));

            AssertRead(input.Read(0, 10), "abc");
            AssertRead(input.Read(3, 1), string.Empty);
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void Read_ShouldNotExposeDiscardedDataAfterConsume()
        {
            using SourceReader input = new(new StringReader("abcdef"));

            AssertRead(input.Read(0, 6), "abcdef");
            Assert.That(input.Consume(3), Is.EqualTo(new SourceLocation(1, 4)));

            AssertRead(input.Read(0, 10), "def");
            Assert.That(input.RetainedLength, Is.EqualTo(3));
        }

        [Test]
        public static void Read_ShouldContinueAcrossShortReads()
        {
            using SourceReader input = new(CreateTextReader("abcdef", maxReadLength: 2).Object);

            AssertRead(input.Read(1, 4), "bcde");
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void Peek_ShouldReturnLookaheadWithoutConsuming()
        {
            using SourceReader input = new(new StringReader("abc"));

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.Peek(1), Is.EqualTo('b'));
            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void Peek_ShouldContinueAcrossShortReads()
        {
            Mock<TextReader> source = CreateTextReader("abcdef", maxReadLength: 2);
            using SourceReader input = new(source.Object);

            Assert.That(input.Peek(5), Is.EqualTo('f'));
            Assert.That(input.Peek(6), Is.EqualTo(-1));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
            source.Verify(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()), Times.Exactly(4));
        }

        [TestCase("", true, TestName = "IsEndOfLine_ShouldRecognizeEndOfSource")]
        [TestCase("\n", true, TestName = "IsEndOfLine_ShouldRecognizeLf")]
        [TestCase("\r\n", true, TestName = "IsEndOfLine_ShouldRecognizeCrLf")]
        [TestCase("\r", false, TestName = "IsEndOfLine_ShouldRejectLoneCr")]
        [TestCase("a", false, TestName = "IsEndOfLine_ShouldRejectRegularCharacter")]
        public static void IsEndOfLine_ShouldRecognizeSupportedTerminators(string source, bool expected)
        {
            using SourceReader input = new(new StringReader(source));

            Assert.That(input.IsEndOfLine(), Is.EqualTo(expected));
        }

        [TestCase("a", 1, true, TestName = "IsEndOfLine_ShouldRecognizeEndOfSourceAtOffset")]
        [TestCase("a\n", 1, true, TestName = "IsEndOfLine_ShouldRecognizeLfAtOffset")]
        [TestCase("a\r\n", 1, true, TestName = "IsEndOfLine_ShouldRecognizeCrLfAtOffset")]
        [TestCase("a\r", 1, false, TestName = "IsEndOfLine_ShouldRejectLoneCrAtOffset")]
        [TestCase("ab", 1, false, TestName = "IsEndOfLine_ShouldRejectRegularCharacterAtOffset")]
        public static void IsEndOfLine_ShouldHonorOffset(string source, int offset, bool expected)
        {
            using SourceReader input = new(new StringReader(source));

            Assert.That(input.IsEndOfLine(offset), Is.EqualTo(expected));
        }

        [TestCase("", 0, TestName = "GetLineBreakLength_ShouldRejectEndOfSource")]
        [TestCase("\n", 1, TestName = "GetLineBreakLength_ShouldRecognizeLf")]
        [TestCase("\r\n", 2, TestName = "GetLineBreakLength_ShouldRecognizeCrLf")]
        [TestCase("\r", 0, TestName = "GetLineBreakLength_ShouldRejectLoneCr")]
        [TestCase("a", 0, TestName = "GetLineBreakLength_ShouldRejectRegularCharacter")]
        public static void GetLineBreakLength_ShouldRecognizeSupportedTerminators(string source, int expected)
        {
            using SourceReader input = new(new StringReader(source));

            Assert.That(input.GetLineBreakLength(), Is.EqualTo(expected));
        }

        [TestCase("a\n", 1, 1, TestName = "GetLineBreakLength_ShouldRecognizeLfAtOffset")]
        [TestCase("a\r\n", 1, 2, TestName = "GetLineBreakLength_ShouldRecognizeCrLfAtOffset")]
        public static void GetLineBreakLength_ShouldHonorOffset(string source, int offset, int expected)
        {
            using SourceReader input = new(new StringReader(source));

            Assert.That(input.GetLineBreakLength(offset), Is.EqualTo(expected));
        }

        [Test]
        public static void Skip_ShouldCountMatchingLookaheadWithoutConsuming()
        {
            using SourceReader input = new(new StringReader(" \t\n  value"));

            Assert.That(input.Skip(0, s_spaces), Is.EqualTo(2));
            Assert.That(input.Skip(3, s_spaces), Is.EqualTo(2));
            AssertRead(input.Read(0, 5), " \t\n  ");
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(8)]
        public static void Skip_ShouldStopAtFirstNonmatchingCharacterAcrossShortReads(int chunkLength)
        {
            using SourceReader input = new(CreateTextReader("prefix \t  value", chunkLength).Object, minReadBufferLength: 8);

            Assert.That(input.Skip(6, " \t"), Is.EqualTo(4));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(8)]
        public static void Skip_ShouldReturnMatchingLengthAtEndOfSource(int chunkLength)
        {
            using SourceReader input = new(CreateTextReader("prefix \t  ", chunkLength).Object, minReadBufferLength: 8);

            Assert.That(input.Skip(6, " \t"), Is.EqualTo(4));
        }

        [Test]
        public static void Skip_ShouldReturnZeroForEmptyCharacterSet()
        {
            using SourceReader input = new(new StringReader("value"));

            Assert.That(input.Skip(0, []), Is.Zero);
        }

        [TestCase(5)]
        [TestCase(8)]
        public static void Skip_ShouldReturnZeroWhenOffsetIsAtOrPastEndOfSource(int offset)
        {
            using SourceReader input = new(new StringReader("value"));

            Assert.That(input.Skip(offset, " \t"), Is.Zero);
        }

        [Test]
        public static void Skip_ShouldUseLogicalOffsetAfterConsume()
        {
            using SourceReader input = new(new StringReader("ab  name;tail"), minReadBufferLength: 8);

            _ = input.Read(0, 8);
            input.Consume(2);

            Assert.That(input.Skip(0, s_spaces), Is.EqualTo(2));
        }

        [Test]
        public static void ReadUntil_ShouldUseLogicalOffsetAfterConsume()
        {
            using SourceReader input = new(new StringReader("ab  name;tail"), minReadBufferLength: 8);

            _ = input.Read(0, 8);
            input.Consume(2);

            AssertRead(input.ReadUntil(2, ";"), "name");
        }

        // Growing the buffer for more lookahead must not mutate a span borrowed from the previous buffer.
        [TestCase(8)]
        [TestCase(20)]
        public static void Read_ShouldPreserveBorrowedSpanAcrossGrowth(int count)
        {
            using SourceReader input = new(new StringReader("xxname" + new string(' ', 20)), minReadBufferLength: 8);

            AssertRead(input.Read(0, 8), "xxname  ");
            input.Consume(2);

            ReadOnlySpan<char> name = input.Read(0, 4);

            Assert.That(input.Read(0, count).Length, Is.EqualTo(count));
            AssertRead(name, "name");
            AssertRead(input.Read(0, 4), "name");
        }

        // Rebasing retained input must preserve spans borrowed before the rebase.
        [Test]
        public static void Read_ShouldPreserveBorrowedSpanAcrossRebase()
        {
            const string c_source = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
            using SourceReader input = new(new StringReader(c_source), minReadBufferLength: 8);

            _ = input.Read(0, 32);
            input.Consume(12);

            ReadOnlySpan<char> borrowed = input.Read(0, 6);

            AssertRead(input.Read(0, 24), c_source.Substring(12, 24));
            AssertRead(borrowed, c_source.Substring(12, 6));
        }

        // Repeated small consumes exercise the moving retained window while chunk sizes vary.
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(8)]
        public static void Read_ShouldMaintainFixedLookaheadAcrossSmallConsumes(int chunkLength)
        {
            const string c_source = "0123456789abcdefghijklmnopqrstuvwxyz";
            using SourceReader input = new(CreateTextReader(c_source, chunkLength).Object, minReadBufferLength: 8);

            for (int offset = 0; offset < c_source.Length; offset++)
            {
                AssertRead(input.Read(0, 8), c_source.Substring(offset, Math.Min(8, c_source.Length - offset)));
                input.Consume(1);
            }

            AssertRead(input.Read(0, 8), string.Empty);
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, c_source.Length + 1)));
        }

        [Test]
        public static void AppendTo_ShouldAppendRequestedLookaheadAcrossShortReads()
        {
            Mock<TextReader> source = CreateTextReader("abcdef", maxReadLength: 2);
            using SourceReader input = new(source.Object, minReadBufferLength: 2);
            StringBuilder value = new("prefix:");

            input.AppendTo(value, offset: 1, count: 4);

            Assert.That(value.ToString(), Is.EqualTo("prefix:bcde"));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
            source.Verify(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()), Times.Exactly(3));
        }

        [Test]
        public static void AppendTo_ShouldClampAtEndOfSource()
        {
            using SourceReader input = new(new StringReader("abc"), minReadBufferLength: 2);
            StringBuilder value = new();

            input.AppendTo(value, offset: 1, count: 10);
            input.AppendTo(value, offset: 3, count: 4);

            Assert.That(value.ToString(), Is.EqualTo("bc"));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(input.Peek(0), Is.EqualTo('a'));
        }

        [TestCase(0, 3, "def")]
        [TestCase(2, 8, "fghij")]
        [TestCase(8, 2, "")]
        [TestCase(2, 0, "")]
        public static void AppendTo_ShouldUseLogicalOffsetsAfterConsume(int offset, int count, string expected)
        {
            using SourceReader input = new(new StringReader("abcdefghij"), minReadBufferLength: 4);

            _ = input.Read(0, 8);
            input.Consume(3);

            StringBuilder builder = new();
            input.AppendTo(builder, offset, count);

            Assert.That(builder.ToString(), Is.EqualTo(expected));
        }

        [Test]
        public static void ReadUntil_ShouldStopAtFirstDelimiterWithoutConsuming()
        {
            using SourceReader input = new(new StringReader("name=value;tail"));

            AssertRead(input.ReadUntil(0, "=;"), "name");
            AssertRead(input.ReadUntil(5, ";"), "value");
            AssertRead(input.Read(0, 10), "name=value");
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void ReadUntil_ShouldReadAcrossBufferedChunks()
        {
            Mock<TextReader> source = CreateTextReader("abcd,ef", maxReadLength: 2);
            using SourceReader input = new(source.Object, minReadBufferLength: 2);

            AssertRead(input.ReadUntil(0, ",;"), "abcd");
            AssertRead(input.Read(4, 1), ",");
            source.Verify(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()), Times.Exactly(3));
            source.Verify(static reader => reader.Read(), Times.Never);
        }

        [Test]
        public static void ReadUntil_ShouldReadToEndWhenDelimiterIsMissing()
        {
            Mock<TextReader> source = CreateTextReader("abcdef", maxReadLength: 2);
            using SourceReader input = new(source.Object, minReadBufferLength: 2);

            AssertRead(input.ReadUntil(0, ";"), "abcdef");
            AssertRead(input.Read(0, 6), "abcdef");
            source.Verify(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()), Times.Exactly(4));
            source.Verify(static reader => reader.Read(), Times.Never);
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(8)]
        public static void ReadUntil_ShouldReadToEndAcrossShortReadsForEmptyDelimiterSet(int chunkLength)
        {
            using SourceReader input = new(CreateTextReader("prefixvalue", chunkLength).Object, minReadBufferLength: 8);

            AssertRead(input.ReadUntil(6, []), "value");
        }

        [TestCase(5)]
        [TestCase(8)]
        public static void ReadUntil_ShouldReturnEmptyWhenOffsetIsAtOrPastEndOfSource(int offset)
        {
            using SourceReader input = new(new StringReader("value"));

            AssertRead(input.ReadUntil(offset, ";"), string.Empty);
        }
        [TestCase("")]
        [TestCase("abcdef")]
        [TestCase("a\r\nb\nc")]
        public static void ReadToEnd_ShouldReturnAllRemainingInput(string text)
        {
            using SourceReader input = new(new StringReader(text));

            Assert.That(input.ReadToEnd(), Is.EqualTo(text));
        }

        [Test]
        public static void ReadToEnd_ShouldCombineRetainedSuffixWithUnreadInput()
        {
            using SourceReader input = new(new StringReader("ab\r\ncd\nef"), minReadBufferLength: 4);

            _ = input.Peek(0);
            input.Consume(3);

            Assert.That(input.ReadToEnd(), Is.EqualTo("\ncd\nef"));
        }

        // Lookahead has already observed EOF, so ReadToEnd must use retained text without reading the source again.
        [Test]
        public static void ReadToEnd_ShouldUseRetainedSuffixAfterSourceEnds()
        {
            Mock<TextReader> source = CreateTextReader("abcdef");
            using SourceReader input = new(source.Object, minReadBufferLength: 4);

            _ = input.Read(0, 7);
            input.Consume(2);
            source.Invocations.Clear();

            string content = input.ReadToEnd();

            Assert.That(content, Is.EqualTo("cdef"));
            source.Verify(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);
            source.Verify(static reader => reader.Read(), Times.Never);
        }

        [Test]
        public static void ReadToEnd_ShouldContinueAcrossShortReads()
        {
            using SourceReader input = new(CreateTextReader("ab\r\ncd\nef", maxReadLength: 1).Object, minReadBufferLength: 2);

            _ = input.Peek(0);

            Assert.That(input.ReadToEnd(), Is.EqualTo("ab\r\ncd\nef"));
        }

        [TestCase("", 1, 3)]
        [TestCase("cd", 1, 5)]
        [TestCase("\ncd", 2, 3)]
        [TestCase("\r\ncd", 2, 3)]
        [TestCase("\rcd", 1, 6)]
        [TestCase("\ncd\n", 3, 1)]
        public static void ReadToEnd_ShouldAdvanceLocationFromCurrentPosition(string remaining, int line, int column)
        {
            using SourceReader input = new(new StringReader("ab" + remaining), minReadBufferLength: 2);

            input.Consume(2);
            _ = input.ReadToEnd();

            Assert.That(input.Location, Is.EqualTo(new SourceLocation(line, column)));
        }

        // The CR and LF are split between retained and unread text but still form one line break.
        [Test]
        public static void ReadToEnd_ShouldTrackLineBreakAcrossRetentionBoundary()
        {
            using SourceReader input = new(new StringReader("ab\r\ncd"), minReadBufferLength: 3);

            _ = input.Peek(0);
            input.Consume(2);
            _ = input.ReadToEnd();

            Assert.That(input.Location, Is.EqualTo(new SourceLocation(2, 3)));
        }

        [Test]
        public static void ReadToEnd_ShouldLeaveReaderFullyConsumed()
        {
            using SourceReader input = new(new StringReader("abc\ndef"), minReadBufferLength: 2);

            _ = input.Peek(0);
            _ = input.ReadToEnd();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(input.EndOfSource, Is.True);
                    Assert.That(input.RetainedLength, Is.Zero);
                    Assert.That(input.Peek(0), Is.EqualTo(-1));
                    Assert.That(input.Read(0, 1).IsEmpty, Is.True);
                    Assert.That(input.ReadUntil(0, []).IsEmpty, Is.True);
                }
            );
        }

        [Test]
        public static void ReadToEnd_ShouldBeIdempotentAfterExhaustion()
        {
            Mock<TextReader> source = CreateTextReader("abc\ndef");
            using SourceReader input = new(source.Object);

            _ = input.ReadToEnd();
            SourceLocation location = input.Location;
            source.Invocations.Clear();

            string content = input.ReadToEnd();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(content, Is.Empty);
                    Assert.That(input.Location, Is.EqualTo(location));
                }
            );
            source.Verify(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);
            source.Verify(static reader => reader.Read(), Times.Never);
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void GetLocation_ShouldCalculateLookaheadWithoutConsuming(string lineBreak)
        {
            string sourceText = $"ab{lineBreak}cd{lineBreak}ef";
            using SourceReader input = new(new StringReader(sourceText));

            Assert.That(input.GetLocation(sourceText.Length - 1), Is.EqualTo(new SourceLocation(3, 2)));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(input.Peek(0), Is.EqualTo('a'));
        }

        [Test]
        public static void GetLocation_ShouldUseOffsetsRelativeToPreviousConsumption()
        {
            using SourceReader input = new(new StringReader("ab\ncd\nef"));

            Assert.That(input.Consume(3), Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(input.GetLocation(3), Is.EqualTo(new SourceLocation(3, 1)));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(2, 1)));
        }

        [TestCase(1)]
        [TestCase(2)]
        public static void GetLocation_ShouldReturnEndOfSourceInsertionPosition(int offset)
        {
            using SourceReader input = new(new StringReader("-"));

            Assert.That(input.GetLocation(offset), Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase(-1)]
        [TestCase(4)]
        public static void Consume_ShouldRejectInvalidCountsWithoutDiscardingInput(int position)
        {
            using SourceReader input = new
            (
                new StringReader("ab\nc"),
                minReadBufferLength: 2
            );
            input.Consume(1);

            ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => input.Consume(position))!;

            Assert.That(error.ParamName, Is.EqualTo("position"));
            Assert.That(error.Message, Does.Contain(Properties.Resources.SourceReader_InvalidConsumeCount));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(input.ReadToEnd(), Is.EqualTo("b\nc"));
        }

        // A CRLF advances the line when its LF is consumed, even when code units are committed separately.
        [Test]
        public static void Consume_ShouldTrackLocationCharacterByCharacter()
        {
            using SourceReader input = new(new StringReader("ab\r\nc"));

            Assert.That(input.Consume(1), Is.EqualTo(new SourceLocation(1, 2)));
            Assert.That(input.Consume(1), Is.EqualTo(new SourceLocation(1, 3)));
            Assert.That(input.Consume(1), Is.EqualTo(new SourceLocation(1, 4)));
            Assert.That(input.Consume(1), Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(input.Consume(1), Is.EqualTo(new SourceLocation(2, 2)));
        }

        [TestCase("\n", TestName = "Consume_ShouldTrackLocationAcrossLf")]
        [TestCase("\r\n", TestName = "Consume_ShouldTrackLocationAcrossCrLf")]
        public static void Consume_ShouldTrackLocationAcrossSupportedLineBreaks(string lineBreak)
        {
            string inputText = $"ab{lineBreak}cd{lineBreak}ef";
            using SourceReader input = new(new StringReader(inputText));

            AssertRead(input.Read(0, inputText.Length), inputText);

            SourceLocation location = input.Consume(inputText.Length - 1);

            Assert.That(location, Is.EqualTo(new SourceLocation(3, 2)));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(3, 2)));
            Assert.That(input.Peek(0), Is.EqualTo('f'));
        }

        [Test]
        public static void Peek_ShouldBufferOneChunkAtATime()
        {
            using SourceReader input = new(new StringReader(new string('a', 4097)));

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.RetainedLength, Is.EqualTo(4096));

            AssertRead(input.Read(0, 4096), new string('a', 4096));
            Assert.That(input.Peek(4096), Is.EqualTo('a'));
            Assert.That(input.RetainedLength, Is.EqualTo(4097));
        }

        [Test]
        public static void Consume_ShouldRetainUnconsumedLookahead()
        {
            Mock<TextReader> source = CreateTextReader("abcdef");
            using SourceReader input = new(source.Object);

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            AssertRead(input.Read(0, 2), "ab");

            SourceLocation location = input.Consume(2);

            Assert.That(location, Is.EqualTo(new SourceLocation(1, 3)));
            Assert.That(input.Location, Is.EqualTo(new SourceLocation(1, 3)));
            Assert.That(input.RetainedLength, Is.EqualTo(4));
            AssertRead(input.Read(0, 4), "cdef");
            source.Verify(static reader => reader.Read(It.IsAny<char[]>(), It.IsAny<int>(), It.IsAny<int>()), Times.Once);
        }

        [Test]
        public static void Consume_ShouldMaintainRetainedWindowAcrossRefills()
        {
            using SourceReader input = new(CreateTextReader("ab\ncdef\ngh").Object, minReadBufferLength: 4);

            AssertRead(input.Read(0, 4), "ab\nc");

            int retainedLength = input.RetainedLength;

            Assert.That(input.Consume(3), Is.EqualTo(new SourceLocation(2, 1)));
            Assert.That(input.RetainedLength, Is.EqualTo(retainedLength - 3));
            AssertRead(input.Read(0, 4), "cdef");

            retainedLength = input.RetainedLength;

            Assert.That(input.Consume(2), Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(input.RetainedLength, Is.EqualTo(retainedLength - 2));
            AssertRead(input.Read(0, 3), "ef\n");

            retainedLength = input.RetainedLength;

            Assert.That(input.Consume(3), Is.EqualTo(new SourceLocation(3, 1)));
            Assert.That(input.RetainedLength, Is.EqualTo(retainedLength - 3));
            Assert.That(input.Peek(0), Is.EqualTo('g'));

            retainedLength = input.RetainedLength;

            Assert.That(input.Consume(1), Is.EqualTo(new SourceLocation(3, 2)));
            Assert.That(input.RetainedLength, Is.EqualTo(retainedLength - 1));
            AssertRead(input.Read(0, 1), "h");
        }

        [Test]
        public static void Consume_ShouldMaintainRetainedWindowAfterEndOfSource()
        {
            using SourceReader input = new(new StringReader("ab\ncdef\nghijklm"), minReadBufferLength: 8);

            _ = input.ReadUntil(0, ";");
            Assert.That(input.EndOfSource, Is.True);

            Assert.That(input.Consume(8), Is.EqualTo(new SourceLocation(3, 1)));
            AssertRead(input.Read(0, 8), "ghijklm");

            Assert.That(input.Consume(3), Is.EqualTo(new SourceLocation(3, 4)));
            AssertRead(input.Read(0, 8), "jklm");

            Assert.That(input.Consume(4), Is.EqualTo(new SourceLocation(3, 8)));

            Assert.Multiple(() =>
            {
                Assert.That(input.RetainedLength, Is.Zero);
                Assert.That(input.Peek(0), Is.EqualTo(-1));
                Assert.That(input.EndOfSource, Is.True);
            });
        }
    }
}
