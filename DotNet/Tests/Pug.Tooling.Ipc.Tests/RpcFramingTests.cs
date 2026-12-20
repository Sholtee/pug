/********************************************************************************
* RpcFramingTests.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tooling.Ipc.Tests
{
    [TestFixture]
    internal sealed class RpcFramingTests
    {
        [Test]
        public async Task GetAsyncEnumerator_ShouldCancelFrameReads()
        {
            using MemoryStream input = new();
            RpcFraming reader = new(input);
            IAsyncEnumerator<byte[]> frames = reader.GetAsyncEnumerator
            (
                new CancellationToken(canceled: true)
            );

            await using (frames.ConfigureAwait(false))
            {
                await Assert
                    .CatchAsync<OperationCanceledException>
                    (
                        () => frames.MoveNextAsync().AsTask()
                    )
                    .ConfigureAwait(false);
            }
        }

        [TestCase(1)]
        [TestCase(3)]
        public async Task ReadAsync_ShouldReassembleSplitFrames(int chunkSize)
        {
            using MemoryStream source = new("Content-Length: 5\r\n\r\n\"雪\""u8.ToArray());
            Mock<Stream> input = new(MockBehavior.Strict);
            input
                .Setup
                (
                    stream => stream.ReadAsync(It.IsAny<Memory<byte>>(), It.IsAny<CancellationToken>())
                )
                .Returns
                (
                    (Memory<byte> buffer, CancellationToken token) =>
                        source.ReadAsync(buffer[..Math.Min(chunkSize, buffer.Length)], token)
                );
            RpcFraming reader = new(input.Object);

            Assert.That(await reader.ReadAsync().ConfigureAwait(false), Is.EqualTo("\"雪\""u8.ToArray()));
        }

        [Test]
        public async Task ReadAsync_ShouldPreserveFollowingFrames()
        {
            using MemoryStream input = new("Content-Length: 0\r\n\r\nContent-Length: 2\r\n\r\n{}"u8.ToArray());
            RpcFraming reader = new(input);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(await reader.ReadAsync().ConfigureAwait(false), Is.Empty);
                Assert.That(await reader.ReadAsync().ConfigureAwait(false), Is.EqualTo("{}"u8.ToArray()));
                Assert.That(await reader.ReadAsync().ConfigureAwait(false), Is.Null);
            }
        }

        [Test]
        public async Task ReadAsync_ShouldLeaveBufferedFrameAvailableAfterCancellation()
        {
            using MemoryStream input = new("Content-Length: 0\r\n\r\nContent-Length: 2\r\n\r\n{}"u8.ToArray());
            RpcFraming reader = new(input);
            CancellationToken cancellation = new(canceled: true);

            Assert.That(await reader.ReadAsync().ConfigureAwait(false), Is.Empty);

            OperationCanceledException? error = await Assert
                .ThrowsAsync<OperationCanceledException>
                (
                    () => reader.ReadAsync(cancellation).AsTask()
                )
                .ConfigureAwait(false);

            Assert.That(error!.CancellationToken, Is.EqualTo(cancellation));
            Assert.That(await reader.ReadAsync().ConfigureAwait(false), Is.EqualTo("{}"u8.ToArray()));
        }

        [TestCase("Content-Length: 1\r\n\r")]
        [TestCase("Content-Length: 5\r\n\r\n1234")]
        public async Task ReadAsync_ShouldRejectTruncatedFrames(string frame)
        {
            using MemoryStream input = new
            (
                Encoding.UTF8.GetBytes(frame)
            );
            RpcFraming reader = new(input);

            await Assert
                .ThrowsAsync<EndOfStreamException>
                (
                    () => reader.ReadAsync().AsTask()
                )
                .ConfigureAwait(false);
        }

        [TestCase("content-length: 0")]
        [TestCase("Content-Length:")]
        [TestCase("Content-Length: ")]
        [TestCase("Content-Length: +0")]
        [TestCase("Content-Length: -1")]
        [TestCase("Content-Length: 1x")]
        [TestCase("Content-Length: 1\0")]
        [TestCase("Content-Length: 2147483648")]
        [TestCase("Content-Length: 4294967296")]
        [TestCase("Content-Length: 16777217")]
        public async Task ReadAsync_ShouldRejectInvalidLengthHeaders(string header)
        {
            using MemoryStream input = new
            (
                Encoding.ASCII.GetBytes(header + "\r\n\r\n")
            );
            RpcFraming reader = new(input);

            await Assert
                .ThrowsAsync<InvalidDataException>
                (
                    () => reader.ReadAsync().AsTask()
                )
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReadAsync_ShouldAcceptTheMaximumHeaderLength()
        {
            using MemoryStream input = new
            (
                // The prefix and terminator occupy 20 of the 128 permitted bytes.
                Encoding.ASCII.GetBytes("Content-Length: " + new string('0', 108) + "\r\n\r\n")
            );
            RpcFraming reader = new(input);

            Assert.That(await reader.ReadAsync().ConfigureAwait(false), Is.Empty);
        }

        [Test]
        public async Task ReadAsync_ShouldRejectAnOversizedHeader()
        {
            using MemoryStream input = new
            (
                Encoding.ASCII.GetBytes("Content-Length: " + new string('0', 109) + "\r\n\r\n")
            );
            RpcFraming reader = new(input);

            await Assert
                .ThrowsAsync<InvalidDataException>
                (
                    () => reader.ReadAsync().AsTask()
                )
                .ConfigureAwait(false);
        }

        [Test]
        public async Task WriteAsync_ShouldPrefixTheUtf8ByteCount()
        {
            using MemoryStream output = new();

            await RpcFraming.WriteAsync
            (
                output,
                "\"雪\""u8.ToArray()
            )
            .ConfigureAwait(false);

            Assert.That(output.ToArray(), Is.EqualTo("Content-Length: 5\r\n\r\n\"雪\""u8.ToArray()));
        }

        [Test]
        public async Task WriteAsync_ShouldRejectOversizedBodies()
        {
            using MemoryStream output = new();
            byte[] body = new byte[16_777_217];

            await Assert
                .ThrowsAsync<InvalidDataException>
                (
                    () => RpcFraming.WriteAsync(output, body).AsTask()
                )
                .ConfigureAwait(false);
            Assert.That(output.Length, Is.Zero);
        }
    }
}
