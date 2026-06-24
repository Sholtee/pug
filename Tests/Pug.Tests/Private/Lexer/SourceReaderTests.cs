/********************************************************************************
* SourceReaderTests.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Frozen;
using System.IO;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class SourceReaderTests
    {
        private static readonly FrozenSet<char> s_spaces = new[] { ' ', '\t' }.ToFrozenSet();
        private static readonly FrozenSet<char> s_lineDelimiters = new[] { ':', '\n' }.ToFrozenSet();

        [Test]
        public static void Read_ShouldReturnLookaheadWithoutConsuming()
        {
            ForwardOnlyTextReader source = new("abcdef");
            SourceReader input = new(source);

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.Read(0, 3), Is.EqualTo("abc"));
            Assert.That(input.Read(1, 3), Is.EqualTo("bcd"));
            Assert.That(input.Peek(0), Is.EqualTo('a'));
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
        public static void StartsWith_ShouldMatchLookaheadWithoutConsuming()
        {
            SourceReader input = new(new StringReader("aBcdef"));

            Assert.That(input.StartsWith(0, "abc"), Is.True);
            Assert.That(input.StartsWith(1, "bcd"), Is.True);
            Assert.That(input.StartsWith(1, "BCD"), Is.True);
            Assert.That(input.StartsWith(0, "abd"), Is.False);
            Assert.That(input.StartsWith(0, "abcdefg"), Is.False);
            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void Skip_ShouldCountMatchingLookaheadWithoutConsuming()
        {
            SourceReader input = new(new StringReader(" \t\n  value"));

            Assert.That(input.Skip(0, s_spaces), Is.EqualTo(2));
            Assert.That(input.Skip(3, s_spaces), Is.EqualTo(2));
            Assert.That(input.Read(0, 5), Is.EqualTo(" \t\n  "));
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void ReadUntilChars_ShouldStopBeforeAnyDelimiter()
        {
            SourceReader input = new(new StringReader("abc:def\nrest"));

            Assert.That(input.ReadUntilChars(0, s_lineDelimiters), Is.EqualTo("abc"));
            Assert.That(input.ReadUntilChars(4, s_lineDelimiters), Is.EqualTo("def"));
            Assert.That(input.Peek(3), Is.EqualTo(':'));
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void Commit_ShouldMaintainLocation()
        {
            SourceReader input = new(new StringReader("ab\ncd\nef"));

            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(input.Read(0, 7), Is.EqualTo("ab\ncd\ne"));
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));

            input.Commit(7);

            Assert.That(input.Location, Is.EqualTo(new Location(3, 2)));
            Assert.That(input.Peek(0), Is.EqualTo('f'));
        }

        [Test]
        public static void Peek_ShouldBufferOneChunkAtATime()
        {
            SourceReader input = new(new StringReader(new string('a', 4097)));

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.Buffer.Length, Is.EqualTo(4096));

            Assert.That(input.Read(0, 4096), Is.EqualTo(new string('a', 4096)));
            Assert.That(input.Peek(4096), Is.EqualTo('a'));
            Assert.That(input.Buffer.Length, Is.EqualTo(4097));
        }

        [Test]
        public static void Commit_ShouldDiscardConsumedSegmentAndKeepReadAhead()
        {
            ForwardOnlyTextReader source = new("abcdef");
            SourceReader input = new(source);

            Assert.That(input.Peek(0), Is.EqualTo('a'));
            Assert.That(input.Read(0, 2), Is.EqualTo("ab"));

            input.Commit(2);

            Assert.That(input.Location, Is.EqualTo(new Location(1, 3)));
            Assert.That(input.RetainedLength, Is.EqualTo(4));
            Assert.That(input.Read(0, 4), Is.EqualTo("cdef"));
            Assert.That(source.Position, Is.EqualTo(6));
        }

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
