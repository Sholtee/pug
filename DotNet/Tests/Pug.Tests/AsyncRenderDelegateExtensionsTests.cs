/********************************************************************************
* AsyncRenderDelegateExtensionsTests.cs                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tests
{
    using TestUtilities;

    [TestFixture]
    internal sealed class AsyncRenderDelegateExtensionsTests
    {
        [Test]
        public async Task RenderStringAsync_ShouldDecodeCompleteUtf8Output([Values("", "<p>Hello</p>", "<p>Árvíztűrő tükörfúrógép 中文 🐶</p>")] string markup)
        {
            Mock<AsyncRenderDelegate<string>> renderer = new();
            renderer
                .Setup(static render => render(It.IsAny<RenderRequest<string>>(), It.IsAny<RenderOptions>()))
                .Returns
                (
                    async (RenderRequest<string> request, RenderOptions _) =>
                    {
                        await Task.Yield();
                        using StreamWriter writer = new(request.Output, new UTF8Encoding(false), 1024, true);
                        await writer.WriteAsync(markup).ConfigureAwait(false);
                    }
                );

            string actual = await renderer.Object.RenderStringAsync("data", new RenderOptions()).ConfigureAwait(false);

            Assert.That(actual, Is.EqualTo(markup));
        }

        [Test]
        public async Task RenderStringAsync_ShouldPassOptionsUnchanged()
        {
            RenderOptions options = new() { PrettyPrint = true };
            Mock<AsyncRenderDelegate<string>> renderer = new();
            renderer.Setup(static render => render(It.IsAny<RenderRequest<string>>(), It.IsAny<RenderOptions>())).Returns(default(ValueTask));

            await renderer.Object.RenderStringAsync("data", options).ConfigureAwait(false);

            renderer.Verify
            (
                render => render(It.IsAny<RenderRequest<string>>(), It.Is<RenderOptions>(actual => ReferenceEquals(actual, options))),
                Times.Once
            );
        }

        [Test]
        public async Task RenderStringAsync_ShouldPropagateRendererException([Values] bool faultedTask)
        {
            InvalidOperationException expected = new();
            Mock<AsyncRenderDelegate<string>> renderer = new(MockBehavior.Strict);
            var invocation = renderer.Setup(static render => render(It.IsAny<RenderRequest<string>>(), It.IsAny<RenderOptions>()));

            if (faultedTask)
                invocation.Returns(new ValueTask(Task.FromException(expected)));
            else
                invocation.Throws(expected);

            InvalidOperationException? actual = await Assert.ThrowsTaskAsync<InvalidOperationException>
            (
                () => renderer.Object.RenderStringAsync("data", new RenderOptions()).AsTask()
            ).ConfigureAwait(false);

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public async Task RenderStringAsync_ShouldDisposeOutputAfterRendering([Values] bool fails)
        {
            Mock<AsyncRenderDelegate<string>> renderer = new();
            renderer
                .Setup(static render => render(It.IsAny<RenderRequest<string>>(), It.IsAny<RenderOptions>()))
                .Returns(fails ? new ValueTask(Task.FromException(new InvalidOperationException())) : default);

            if (fails)
                await Assert.ThrowsTaskAsync<InvalidOperationException>(() => renderer.Object.RenderStringAsync("data", new RenderOptions()).AsTask()).ConfigureAwait(false);
            else
                await renderer.Object.RenderStringAsync("data", new RenderOptions()).ConfigureAwait(false);

            renderer.Verify
            (
                render => render(It.Is<RenderRequest<string>>(request => !request.Output.CanWrite), It.IsAny<RenderOptions>()),
                Times.Once
            );
        }

        [Test]
        public async Task RenderStringAsync_ShouldRejectNullRenderer()
        {
            ArgumentNullException? exception = await Assert.ThrowsTaskAsync<ArgumentNullException>
            (
                async () =>
                {
                    await ((AsyncRenderDelegate<string>) null!).RenderStringAsync("unused", new RenderOptions()).ConfigureAwait(false);
                }
            ).ConfigureAwait(false);

            Assert.That(exception!.ParamName, Is.EqualTo("del"));
        }

        [Test]
        public async Task RenderStringAsync_ShouldRejectNullOptionsBeforeInvokingRenderer()
        {
            Mock<AsyncRenderDelegate<string>> renderer = new();

            ArgumentNullException? exception = await Assert.ThrowsTaskAsync<ArgumentNullException>(() => renderer.Object.RenderStringAsync("data", null!).AsTask()).ConfigureAwait(false);

            Assert.That(exception!.ParamName, Is.EqualTo("options"));
            renderer.VerifyNoOtherCalls();
        }

        [Test]
        public async Task RenderStringAsync_ShouldForwardInvocationToken()
        {
            using CancellationTokenSource source = new();
            Mock<AsyncRenderDelegate<string>> renderer = new();

            await renderer.Object.RenderStringAsync
            (
                "data",
                new RenderOptions(),
                source.Token
            )
            .ConfigureAwait(false);

            renderer.Verify
            (
                render => render
                (
                    It.Is<RenderRequest<string>>(request => request.CancellationToken == source.Token),
                    It.IsAny<RenderOptions>()
                ),
                Times.Once
            );
        }

        [Test]
        public async Task RenderStringAsync_ShouldPropagateRendererCancellation()
        {
            CancellationToken rendererCancellation = new(canceled: true);
            Mock<AsyncRenderDelegate<string>> renderer = new();
            renderer
                .Setup
                (
                    render => render
                    (
                        It.Is<RenderRequest<string>>(request => request.CancellationToken == rendererCancellation),
                        It.IsAny<RenderOptions>()
                    )
                )
                .Returns<RenderRequest<string>, RenderOptions>
                (
                    async (request, _) => request.CancellationToken.ThrowIfCancellationRequested()
                );

            OperationCanceledException? exception = await Assert.CatchTaskAsync<OperationCanceledException>
            (
                () => renderer.Object.RenderStringAsync
                (
                    "data",
                    new RenderOptions(),
                    rendererCancellation
                )
                .AsTask()
            ).ConfigureAwait(false);

            Assert.That(exception!.CancellationToken, Is.EqualTo(rendererCancellation));
        }

        [Test]
        public static async Task RenderStringAsync_ShouldRejectNullModelBeforeInvokingRenderer()
        {
            Mock<AsyncRenderDelegate<string>> renderer = new();

            ArgumentNullException? exception = await Assert.ThrowsTaskAsync<ArgumentNullException>
            (
                () => renderer.Object.RenderStringAsync(null!, new RenderOptions()).AsTask()
            ).ConfigureAwait(false);

            Assert.That(exception!.ParamName, Is.EqualTo("model"));
            renderer.VerifyNoOtherCalls();
        }
    }
}
