/********************************************************************************
* FileRendererTests.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tooling.Common.Tests
{
    [TestFixture]
    internal sealed class FileRendererTests
    {
        private DirectoryInfo _root = null!;

        private static Task<byte[]> ReadAllBytesAsync(string path) =>
#if NETFRAMEWORK
            Task.FromResult
            (
                File.ReadAllBytes(path)
            );
#else
            File.ReadAllBytesAsync(path);
#endif

        [SetUp]
        public void SetUp() => _root = Directory.CreateDirectory
        (
            Path.Combine
            (
                TestContext.CurrentContext.WorkDirectory,
                Guid.NewGuid().ToString("N")
            )
        );

        [TearDown]
        public void TearDown() => _root.Delete(recursive: true);

        [Test]
        public async Task RenderFileAsync_ShouldPublishCompletedBytes()
        {
            TaskCompletionSource<bool> finishRender = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Mock<AsyncRenderDelegate<byte>> renderer = new(MockBehavior.Strict);
            renderer
                .Setup
                (
                    render => render
                    (
                        It.IsAny<RenderRequest<byte>>(),
                        RenderOptions.Default
                    )
                )
                .Returns<RenderRequest<byte>, RenderOptions>
                (
                    async (request, _) =>
                    {
                        request.Output.WriteByte(0x01);
                        await finishRender.Task.ConfigureAwait(false);
                        request.Output.WriteByte(request.Model);
                    }
                );

            string destination = Path.Combine(_root.FullName, "page.html");
            Task pending = FileRenderer.RenderFileAsync
            (
                renderer.Object,
                (byte) 0xff,
                destination,
                RenderOptions.Default,
                FileRenderer.WriteFileAsync,
                CancellationToken.None
            );
            Assert.That(File.Exists(destination), Is.False);

            finishRender.SetResult(true);
            await pending.ConfigureAwait(false);
            Assert.That(await ReadAllBytesAsync(destination).ConfigureAwait(false), Is.EqualTo(new byte[] { 0x01, 0xff }));
        }

        [Test]
        public async Task RenderFileAsync_CanBeCancelled()
        {
            using CancellationTokenSource cancellation = new();
            Mock<AsyncRenderDelegate<byte>> renderer = new(MockBehavior.Strict);
            renderer
                .Setup
                (
                    render => render
                    (
                        It.Is<RenderRequest<byte>>(request => request.CancellationToken == cancellation.Token),
                        RenderOptions.Default
                    )
                )
                .Returns<RenderRequest<byte>, RenderOptions>
                (
                    async (request, _) =>
                    {
                        request.Output.WriteByte(request.Model);
                        await Task.Delay(Timeout.Infinite, request.CancellationToken).ConfigureAwait(false);
                    }
                );

            string destination = Path.Combine(_root.FullName, "page.html");
            Task pending = FileRenderer.RenderFileAsync
            (
                renderer.Object,
                (byte) 0xff,
                destination,
                RenderOptions.Default,
                FileRenderer.WriteFileAsync,
                cancellation.Token
            );
#if NET8_0_OR_GREATER
            await cancellation.CancelAsync().ConfigureAwait(false);
#else
            cancellation.Cancel();
#endif

#if NETCOREAPP3_1
            Assert.CatchAsync<OperationCanceledException>(() => pending);
#else
            await Assert.CatchAsync<OperationCanceledException>(() => pending).ConfigureAwait(false);
#endif
            Assert.That(File.Exists(destination), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(128 * 1024)]
        public async Task WriteFileAsync_ShouldTruncateToTheRequestedLength(int length)
        {
            string destination = Path.Combine(_root.FullName, "page.html");
            byte[] buffer = Enumerable
                .Repeat((byte) 0xa5, length + 1)
                .ToArray();
            using (FileStream previous = File.Create(destination))
                previous.SetLength(buffer.Length);

            await FileRenderer.WriteFileAsync(destination, buffer, length).ConfigureAwait(false);

            Assert.That(await ReadAllBytesAsync(destination).ConfigureAwait(false), Is.EqualTo(new ArraySegment<byte>(buffer, 0, length)));
        }
    }
}
