/********************************************************************************
* SourceReaderTests.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class SourceReaderTests
    {
        [Test]
        public static void Read_ShouldReturnLookaheadWithoutConsuming()
        {
            ForwardOnlyTextReader source = new("abcdef");
            SourceReader input = new(source);

            Assert.That(input.Read(), Is.EqualTo('a'));
            Assert.That(input.Read(3), Is.EqualTo("abc"));
            Assert.That(input.Read(1, 3), Is.EqualTo("bcd"));
            Assert.That(input.Read(), Is.EqualTo('a'));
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

            Assert.That(input.Peek(), Is.EqualTo('a'));
            Assert.That(input.Peek(1), Is.EqualTo('b'));
            Assert.That(input.Peek(), Is.EqualTo('a'));
            Assert.That(source.Position, Is.EqualTo(3));
            Assert.That(source.BlockReadCount, Is.EqualTo(1));
            Assert.That(source.SingleReadCount, Is.Zero);
        }

        [Test]
        public static void Commit_ShouldMaintainLocation()
        {
            SourceReader input = new(new StringReader("ab\ncd\nef"));

            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(input.Read(7), Is.EqualTo("ab\ncd\ne"));
            Assert.That(input.Location, Is.EqualTo(new Location(1, 1)));

            input.Commit(7);

            Assert.That(input.Location, Is.EqualTo(new Location(3, 2)));
            Assert.That(input.Read(), Is.EqualTo('f'));
        }

        [Test]
        public static void Peek_ShouldBufferOneChunkAtATime()
        {
            SourceReader input = new(new StringReader(new string('a', 4097)));

            Assert.That(input.Peek(), Is.EqualTo('a'));
            Assert.That(input.Buffer.Length, Is.EqualTo(4096));

            Assert.That(input.Read(4096), Is.EqualTo(new string('a', 4096)));
            Assert.That(input.Peek(4096), Is.EqualTo('a'));
            Assert.That(input.Buffer.Length, Is.EqualTo(4097));
        }

        [Test]
        public static void Commit_ShouldDiscardConsumedSegmentAndKeepReadAhead()
        {
            ForwardOnlyTextReader source = new("abcdef");
            SourceReader input = new(source);

            Assert.That(input.Peek(), Is.EqualTo('a'));
            Assert.That(input.Read(2), Is.EqualTo("ab"));

            input.Commit(2);

            Assert.That(input.Location, Is.EqualTo(new Location(1, 3)));
            Assert.That(input.RetainedLength, Is.EqualTo(4));
            Assert.That(input.Read(4), Is.EqualTo("cdef"));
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
