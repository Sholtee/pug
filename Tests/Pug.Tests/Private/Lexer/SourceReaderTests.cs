/********************************************************************************
* SourceReaderTests.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class SourceReaderTests
    {
        private static readonly char[] s_spaces = [' ', '\t'];

        [Test]
        public static void Read_ShouldReadAheadWithoutConsuming()
        {
            ForwardOnlyTextReader source = new("abcdef");
            SourceReader input = new(source);

            AssertRead(input.Read(0, 3), "abc");
            AssertRead(input.Read(1, 3), "bcd");
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Position, Is.EqualTo(6));
            Assert.That(source.BlockReadCount, Is.EqualTo(1));
            Assert.That(source.SingleReadCount, Is.Zero);
        }

        [Test]
        public static void Peek_ShouldReadAheadWithoutConsuming()
        {
            ForwardOnlyTextReader source = new("abc");
            SourceReader input = new(source);

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.Peek(1), Is.EqualTo('b'));
            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(source.Position, Is.EqualTo(3));
            Assert.That(source.BlockReadCount, Is.EqualTo(1));
            Assert.That(source.SingleReadCount, Is.Zero);
        }

        [Test]
        public static void Skip_ShouldCountMatchingLookaheadWithoutConsuming()
        {
            SourceReader input = new(new StringReader(" \t\n  value"));

            Assert.That(input.Skip(0, s_spaces), Is.EqualTo(2));
            Assert.That(input.Skip(3, s_spaces), Is.EqualTo(2));
            AssertRead(input.Read(0, 5), " \t\n  ");
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadUntil_ShouldReadUntilFirstDelimiterWithoutConsuming()
        {
            SourceReader input = new(new StringReader("name=value;tail"));

            AssertRead(input.ReadUntil(0, "=;"), "name");
            AssertRead(input.ReadUntil(5, ";"), "value");
            AssertRead(input.Read(0, 10), "name=value");
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadUntil_ShouldReadAcrossBufferedChunks()
        {
            ForwardOnlyTextReader source = new("abcd,ef");
            SourceReader input = new(source, minReadBufferLength: 2);

            AssertRead(input.ReadUntil(0, ",;"), "abcd");
            AssertRead(input.Read(4, 1), ",");
            Assert.That(source.Position, Is.EqualTo(6));
            Assert.That(source.BlockReadCount, Is.EqualTo(3));
            Assert.That(source.SingleReadCount, Is.Zero);
        }

        [Test]
        public static void ReadUntil_ShouldReadToEndWhenDelimiterIsMissing()
        {
            ForwardOnlyTextReader source = new("abcdef");
            SourceReader input = new(source, minReadBufferLength: 2);

            AssertRead(input.ReadUntil(0, ";"), "abcdef");
            AssertRead(input.Read(0, 6), "abcdef");
            Assert.That(source.Position, Is.EqualTo(6));
            Assert.That(source.SingleReadCount, Is.Zero);
        }

        [Test]
        public static void Consume_ShouldMaintainLocation()
        {
            SourceReader input = new(new StringReader("ab\ncd\nef"));

            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
            AssertRead(input.Read(0, 7), "ab\ncd\ne");
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));

            Location location = input.Consume(7);

            Assert.That(location, Is.EqualTo(new Location(3, 2)));
            Assert.That(input.Location, Is.EqualTo(new Location(3, 2)));
            Assert.That(input.Peek(0), Is.EqualTo('f'));
        }

        [TestCase("\n", TestName = "Commit_ShouldMaintainLocation_WithLf")]
        [TestCase("\r\n", TestName = "Commit_ShouldMaintainLocation_WithCrLf")]
        public static void Consume_ShouldMaintainLocationWithSupportedLineBreaks(string lineBreak)
        {
            string inputText = $"ab{lineBreak}cd{lineBreak}ef";
            SourceReader input = new(new StringReader(inputText));

            AssertRead(input.Read(0, inputText.Length), inputText);

            Location location = input.Consume(inputText.Length - 1);

            Assert.That(location, Is.EqualTo(new Location(3, 2)));
            Assert.That(input.Location, Is.EqualTo(new Location(3, 2)));
            Assert.That(input.Peek(0), Is.EqualTo('f'));
        }

        [Test]
        public static void Peek_ShouldBufferOneChunkAtATime()
        {
            SourceReader input = new(new StringReader(new string('a', 4097)));

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.RetainedLength, Is.EqualTo(4096));

            AssertRead(input.Read(0, 4096), new string('a', 4096));
            Assert.That(input.Peek(4096), Is.EqualTo('a'));
            Assert.That(input.RetainedLength, Is.EqualTo(4097));
        }

        [Test]
        public static void Consume_ShouldDiscardConsumedSegmentAndKeepReadAhead()
        {
            ForwardOnlyTextReader source = new("abcdef");
            SourceReader input = new(source);

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            AssertRead(input.Read(0, 2), "ab");

            Location location = input.Consume(2);

            Assert.That(location, Is.EqualTo(new Location(1, 3)));
            Assert.That(input.Location, Is.EqualTo(new Location(1, 3)));
            Assert.That(input.RetainedLength, Is.EqualTo(4));
            AssertRead(input.Read(0, 4), "cdef");
            Assert.That(source.Position, Is.EqualTo(6));
            Assert.That(source.BlockReadCount, Is.EqualTo(1));
        }

        private static void AssertRead(ReadOnlySpan<char> actual, string expected) =>
            Assert.That(actual.SequenceEqual(expected.AsSpan()), Is.True);

        private sealed class ForwardOnlyTextReader(string source) : TextReader
        {
            public int Position { get; private set; }

            public int BlockReadCount { get; private set; }

            public int SingleReadCount { get; private set; }

            public override int Read()
            {
                SingleReadCount++;

                return Position == source.Length
                    ? -1
                    : source[Position++];
            }

            public override int Read(char[] buffer, int index, int count)
            {
                BlockReadCount++;

                int remainingChars = source.Length - Position;

                if (remainingChars == 0)
                    return 0;

                int readChars = count > remainingChars
                    ? remainingChars
                    : count;

                source.CopyTo(Position, buffer, index, readChars);
                Position += readChars;

                return readChars;
            }
        }
    }
}
