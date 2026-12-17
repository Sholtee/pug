/********************************************************************************
* TemplateCompilerTests.Render.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    /// <summary>Provides observable model access and template work for render cancellation tests.</summary>
    [SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Generated assemblies reference this public fixture model contract.")]
    public interface IRenderCancellationModel
    {
        Action Work { get; }
    }

    internal static partial class TemplateCompilerTests
    {
        [Test]
        public static async Task RenderAsync_ShouldRejectDefaultRequest()
        {
            AsyncRenderDelegate<EmptyModel> render = s_compiler
                .CompileText<EmptyModel>("p text")
                .RenderDelegate!;

            ArgumentNullException? exception = await Assert.ThrowsTaskAsync<ArgumentNullException>
            (
                () => render(default, new RenderOptions()).AsTask()
            ).ConfigureAwait(false);

            Assert.That(exception!.ParamName, Is.EqualTo("__pug_request.Output"));
        }

        [Test]
        public static async Task RenderAsync_ShouldAcceptEmptyRequest()
        {
            AsyncRenderDelegate<EmptyModel> render = s_compiler
                .CompileText<EmptyModel>("p Discarded")
                .RenderDelegate!;

            await Assert.DoesNotThrowTaskAsync
            (
                () => render(RenderRequest.Empty, RenderOptions.Default).AsTask()
            ).ConfigureAwait(false);
        }

        [Test]
        public static async Task RenderAsync_ShouldUseCustomizedEmptyRequestOutput()
        {
            AsyncRenderDelegate<EmptyModel> render = s_compiler
                .CompileText<EmptyModel>("p Captured")
                .RenderDelegate!;
            using MemoryStream output = new();

            await render
            (
                RenderRequest.Empty with
                {
                    Output = output
                },
                RenderOptions.Default
            )
            .ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Captured</p>"));
        }

        // A with initializer can populate only Output on a default struct, bypassing required-member checks.
        [Test]
        public static async Task RenderAsync_ShouldRejectMissingModelBeforeUsingOutput()
        {
            AsyncRenderDelegate<EmptyModel> render = s_compiler
                .CompileText<EmptyModel>("p text")
                .RenderDelegate!;
            Mock<Stream> output = new(MockBehavior.Strict);
            RenderRequest<EmptyModel> request = default(RenderRequest<EmptyModel>) with { Output = output.Object };

            ArgumentNullException? exception = await Assert.ThrowsTaskAsync<ArgumentNullException>
            (
                () => render(request, new RenderOptions()).AsTask()
            ).ConfigureAwait(false);

            Assert.That(exception!.ParamName, Is.EqualTo("__pug_request.Model"));
            output.VerifyNoOtherCalls();
        }

        [Test]
        public static async Task RenderAsync_ShouldPropagateModelGetterFailureBeforeUsingOutput()
        {
            InvalidOperationException expected = new();
            Mock<IRenderCancellationModel> model = new();
            model
                .SetupGet(value => value.Work)
                .Throws(expected);
            AsyncRenderDelegate<IRenderCancellationModel> render = s_compiler
                .CompileText<IRenderCancellationModel>("p text")
                .RenderDelegate!;
            Mock<Stream> output = new(MockBehavior.Strict);

            InvalidOperationException? actual = await Assert.ThrowsTaskAsync<InvalidOperationException>
            (
                () => render
                (
                    new RenderRequest<IRenderCancellationModel>
                    {
                        Output = output.Object,
                        Model = model.Object
                    },
                    new RenderOptions()
                )
                .AsTask()
            ).ConfigureAwait(false);

            Assert.That(actual, Is.SameAs(expected));
            output.VerifyNoOtherCalls();
        }

        [Test]
        public static async Task RenderAsync_ShouldObserveCancellationWhenCompletingEmptyTemplate()
        {
            AsyncRenderDelegate<EmptyModel> render = s_compiler
                .CompileText<EmptyModel>(string.Empty)
                .RenderDelegate!;
            CancellationToken token = new(true);
            using MemoryStream output = new();

            OperationCanceledException exception = (await Assert.ThrowsTaskAsync<OperationCanceledException>
            (
                () => render
                (
                    RenderRequest.Empty with
                    {
                        Output = output,
                        CancellationToken = token
                    },
                    new RenderOptions()
                )
                .AsTask()
            ).ConfigureAwait(false))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(token));
                    Assert.That(output.CanWrite, Is.True);
                }
            );
        }

        [Test]
        public static async Task RenderAsync_ShouldDiscardBufferedOutputWhenCanceled()
        {
            using CancellationTokenSource source = new();
            Mock<Action> step = new();
            step
                .Setup(callback => callback())
                .Callback(source.Cancel);
            Mock<IRenderCancellationModel> model = new();
            model
                .SetupGet(value => value.Work)
                .Returns(step.Object);
            AsyncRenderDelegate<IRenderCancellationModel> render = s_compiler
                .CompileText<IRenderCancellationModel>("p buffered\n- Work();")
                .RenderDelegate!;
            using MemoryStream output = new();

            OperationCanceledException exception = (await Assert.ThrowsTaskAsync<OperationCanceledException>
            (
                () => render
                (
                    new RenderRequest<IRenderCancellationModel>
                    {
                        Output = output,
                        Model = model.Object,
                        CancellationToken = source.Token
                    },
                    new RenderOptions()
                )
                .AsTask()
            ).ConfigureAwait(false))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(source.Token));
                    Assert.That(output.Length, Is.Zero);
                    Assert.That(output.CanWrite, Is.True);
                }
            );
        }

        [Test]
        public static async Task RenderAsync_ShouldPreserveFilterFailureWithoutFlushingBufferedOutput()
        {
            InvalidOperationException expected = new();
            Mock<AsyncFilterDelegate> filter = new(MockBehavior.Strict);
            filter
                .Setup
                (
                    callback => callback(It.IsAny<FilterRequest>())
                )
                .ThrowsAsync(expected);
            AsyncRenderDelegate<EmptyModel> render = s_compiler
                .CompileText<EmptyModel>("p buffered\n:fail")
                .RenderDelegate!;

            // Flushing the buffered markup would throw and mask the filter failure.
            Mock<Stream> output = new(MockBehavior.Strict);
            output
                .SetupGet(stream => stream.CanWrite)
                .Returns(true);

            InvalidOperationException actual = (await Assert.ThrowsTaskAsync<InvalidOperationException>
            (
                () => render
                (
                    RenderRequest.Empty with
                    {
                        Output = output.Object
                    },
                    RenderOptions.Default.WithFilter("fail", filter.Object)
                )
                .AsTask()
            ).ConfigureAwait(false))!;

            Assert.That(actual, Is.SameAs(expected));
            output.Verify
            (
                stream => stream.Write
                (
                    It.IsAny<byte[]>(),
                    It.IsAny<int>(),
                    It.IsAny<int>()
                ),
                Times.Never
            );
            output.Verify
            (
                stream => stream.Flush(),
                Times.Never
            );
            output.Verify
            (
                stream => stream.Close(),
                Times.Never
            );
        }

        [TestCase("p= cancellation.CanBeCanceled")]
        [TestCase("mixin panel()\n  p= cancellation.CanBeCanceled\n+panel()")]
        [TestCase("mixin panel()\n  block\n+panel()\n  p= cancellation.CanBeCanceled")]
        public static async Task RenderAsync_ShouldExposeInvocationTokenToTemplateCode(string template)
        {
            using CancellationTokenSource source = new();
            AsyncRenderDelegate<EmptyModel> render = s_compiler
                .CompileText<EmptyModel>(template)
                .RenderDelegate!;

            string html = await render.RenderStringAsync
            (
                EmptyModel.Instance,
                new RenderOptions(),
                source.Token
            )
            .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>True</p>"));
        }

        [Test]
        public static async Task RenderAsync_ShouldAllowMixinParameterToShadowCancellation()
        {
            AsyncRenderDelegate<EmptyModel> render = s_compiler
                .CompileText<EmptyModel>("mixin panel(int cancellation)\n  p= cancellation\n+panel(7)")
                .RenderDelegate!;

            string html = await render.RenderStringAsync
            (
                EmptyModel.Instance,
                new RenderOptions()
            )
            .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>7</p>"));
        }
    }
}
