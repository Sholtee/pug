/********************************************************************************
* AsyncRenderDelegateExtensionsTests.cs                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture(false)]
    [TestFixture(true)]
    internal sealed class AsyncRenderDelegateExtensionsTests(bool typed)
    {
        private ValueTask<string> Render(AsyncRenderDelegate renderer, RenderingOptions<string> options)
        {
            if (!typed)
                return renderer.RenderStringAsync(options);

            AsyncRenderDelegate<string> typedRenderer = (output, receivedOptions) => renderer(output, receivedOptions);
            return typedRenderer.RenderStringAsync(options);
        }

        [Test]
        public async Task RenderStringAsync_ShouldDecodeCompleteUtf8Output([Values("", "<p>Hello</p>", "<p>Árvíztűrő tükörfúrógép 中文 🐶</p>")] string markup)
        {
            Mock<AsyncRenderDelegate> renderer = new();
            renderer
                .Setup(static render => render(It.IsAny<Stream>(), It.IsAny<RenderingOptions>()))
                .Returns
                (
                    async (Stream output, RenderingOptions _) =>
                    {
                        await Task.Yield();
                        using StreamWriter writer = new(output, new UTF8Encoding(false), 1024, true);
                        await writer.WriteAsync(markup).ConfigureAwait(false);
                    }
                );

            string actual = await Render(renderer.Object, new RenderingOptions<string> { Model = "unused" }).ConfigureAwait(false);

            Assert.That(actual, Is.EqualTo(markup));
        }

        [Test]
        public async Task RenderStringAsync_ShouldPassOptionsUnchanged()
        {
            RenderingOptions<string> options = new() { Model = "page data", PrettyPrint = true };
            Mock<AsyncRenderDelegate> renderer = new();
            renderer.Setup(static render => render(It.IsAny<Stream>(), It.IsAny<RenderingOptions>())).Returns(default(ValueTask));

            await Render(renderer.Object, options).ConfigureAwait(false);

            renderer.Verify
            (
                render => render(It.IsAny<Stream>(), It.Is<RenderingOptions>(actual => ReferenceEquals(actual, options))),
                Times.Once
            );
        }

        [Test]
        public void RenderStringAsync_ShouldPropagateRendererException([Values] bool faultedTask)
        {
            InvalidOperationException expected = new();
            Mock<AsyncRenderDelegate> renderer = new(MockBehavior.Strict);
            var invocation = renderer.Setup(static render => render(It.IsAny<Stream>(), It.IsAny<RenderingOptions>()));

            if (faultedTask)
                invocation.Returns(new ValueTask(Task.FromException(expected)));
            else
                invocation.Throws(expected);

            InvalidOperationException? actual = Assert.ThrowsAsync<InvalidOperationException>
            (
                () => Render(renderer.Object, new RenderingOptions<string> { Model = "unused" }).AsTask()
            );

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public async Task RenderStringAsync_ShouldDisposeOutputAfterRendering([Values] bool fails)
        {
            Mock<AsyncRenderDelegate> renderer = new();
            renderer
                .Setup(static render => render(It.IsAny<Stream>(), It.IsAny<RenderingOptions>()))
                .Returns(fails ? new ValueTask(Task.FromException(new InvalidOperationException())) : default);

            if (fails)
                Assert.ThrowsAsync<InvalidOperationException>(() => Render(renderer.Object, new RenderingOptions<string> { Model = "unused" }).AsTask());
            else
                await Render(renderer.Object, new RenderingOptions<string> { Model = "unused" }).ConfigureAwait(false);

            renderer.Verify
            (
                render => render(It.Is<Stream>(output => !output.CanWrite), It.IsAny<RenderingOptions>()),
                Times.Once
            );
        }

        [Test]
        public void RenderStringAsync_ShouldRejectNullRenderer()
        {
            ArgumentNullException? exception = Assert.ThrowsAsync<ArgumentNullException>
            (
                async () =>
                {
                    if (typed)
                        await ((AsyncRenderDelegate<string>) null!).RenderStringAsync(new RenderingOptions<string> { Model = "unused" }).ConfigureAwait(false);
                    else
                        await ((AsyncRenderDelegate) null!).RenderStringAsync(new RenderingOptions()).ConfigureAwait(false);
                }
            );

            Assert.That(exception!.ParamName, Is.EqualTo("self"));
        }

        [Test]
        public void RenderStringAsync_ShouldRejectNullOptionsBeforeInvokingRenderer()
        {
            Mock<AsyncRenderDelegate> renderer = new();

            ArgumentNullException? exception = Assert.ThrowsAsync<ArgumentNullException>(() => Render(renderer.Object, null!).AsTask());

            Assert.That(exception!.ParamName, Is.EqualTo("options"));
            renderer.VerifyNoOtherCalls();
        }
    }
}
