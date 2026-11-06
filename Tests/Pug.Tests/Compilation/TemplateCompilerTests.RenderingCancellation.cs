/********************************************************************************
* TemplateCompilerTests.RenderingCancellation.cs                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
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
        public static void RenderAsync_ShouldObserveCancellationWhenCompletingEmptyTemplate()
        {
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<EmptyModel>(string.Empty)
                .RenderDelegate!;
            CancellationToken token = new(true);
            using MemoryStream output = new();

            OperationCanceledException exception = Assert.ThrowsAsync<OperationCanceledException>
            (
                () => render
                (
                    new RenderRequest<EmptyModel>
                    {
                        Output = output,
                        Model = EmptyModel.Instance,
                        CancellationToken = token
                    },
                    new RenderOptions()
                )
                .AsTask()
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(token));
                    Assert.That(output.Length, Is.Zero);
                    Assert.That(output.CanWrite, Is.True);
                }
            );
        }

        [TestCase("p buffered\n- Work();")]
        [TestCase("p buffered\n- Work();\np after")]
        public static void RenderAsync_ShouldDiscardBufferedOutputWhenCanceled(string template)
        {
            using CancellationTokenSource source = new();
            Mock<Action> step = new();
            step
                .Setup
                (
                    callback => callback()
                )
                .Callback(source.Cancel);
            Mock<IRenderCancellationModel> model = new();
            model
                .SetupGet(value => value.Work)
                .Returns(step.Object);
            AsyncRenderDelegate<IRenderCancellationModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<IRenderCancellationModel>(template)
                .RenderDelegate!;
            using MemoryStream output = new();

            OperationCanceledException exception = Assert.ThrowsAsync<OperationCanceledException>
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
            )!;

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

        // A template failure must survive cleanup even when writing the buffered markup would fail too.
        [Test]
        public static void RenderAsync_ShouldPreserveTemplateFailureWithoutFlushingBufferedOutput()
        {
            InvalidOperationException expected = new();
            Mock<Action> step = new();
            step
                .Setup
                (
                    callback => callback()
                )
                .Throws(expected);
            Mock<IRenderCancellationModel> model = new();
            model
                .SetupGet(value => value.Work)
                .Returns(step.Object);
            AsyncRenderDelegate<IRenderCancellationModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<IRenderCancellationModel>("p buffered\n- Work();")
                .RenderDelegate!;
            Mock<Stream> output = new();
            output
                .SetupGet(stream => stream.CanWrite)
                .Returns(true);
            output
                .Setup
                (
                    stream => stream.Write
                    (
                        It.IsAny<byte[]>(),
                        It.IsAny<int>(),
                        It.IsAny<int>()
                    )
                )
                .Throws
                (
                    new IOException()
                );

            InvalidOperationException actual = Assert.ThrowsAsync<InvalidOperationException>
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
            )!;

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

        [Test]
        public static void RenderAsync_ShouldPreserveFilterFailureWithoutFlushingBufferedOutput()
        {
            InvalidOperationException expected = new();
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback(It.IsAny<FilterRequest>())
                )
                .Throws(expected);
            RenderOptions options = new RenderOptions()
                .WithFilter("fail", filter.Object);
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<EmptyModel>("p buffered\n:fail")
                .RenderDelegate!;
            using MemoryStream output = new();

            InvalidOperationException actual = Assert.ThrowsAsync<InvalidOperationException>
            (
                () => render
                (
                    new RenderRequest<EmptyModel>
                    {
                        Output = output,
                        Model = EmptyModel.Instance,
                    },
                    options
                )
                .AsTask()
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(actual, Is.SameAs(expected));
                    Assert.That(output.Length, Is.Zero);
                    Assert.That(output.CanWrite, Is.True);
                }
            );
        }

        // Returning from template C# leaves the element open for writer disposal to complete.
        [Test]
        public static void RenderAsync_ShouldPropagateCompletionFailureAfterEarlyReturn()
        {
            IOException expected = new();
            Mock<Stream> output = new();
            output
                .SetupGet(stream => stream.CanWrite)
                .Returns(true);
            output
                .SetupSequence
                (
                    stream => stream.Write
                    (
                        It.IsAny<byte[]>(),
                        It.IsAny<int>(),
                        It.IsAny<int>()
                    )
                )
                .Throws(expected)
                .Pass();
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<EmptyModel>("section\n  - return;")
                .RenderDelegate!;
            RenderOptions options = new();

            IOException actual = Assert.ThrowsAsync<IOException>
            (
                () => render
                (
                    new RenderRequest<EmptyModel>
                    {
                        Output = output.Object,
                        Model = EmptyModel.Instance,
                    },
                    options
                )
                .AsTask()
            )!;

            Assert.That(actual, Is.SameAs(expected));
            output.Verify
            (
                stream => stream.Write
                (
                    It.IsAny<byte[]>(),
                    It.IsAny<int>(),
                    It.IsAny<int>()
                ),
                Times.Once
            );
            output.Verify
            (
                stream => stream.Close(),
                Times.Never
            );
        }

        // Both renders share the compiled delegate, options, and filter. While the first awaits its
        // filter result, the second completes successfully. Cancelling the first must still use its
        // own token and discard its eventual result, leaving the second render's output intact.
        [Test]
        public static async Task RenderAsync_ShouldIsolateCancellationBetweenOverlappingInvocations()
        {
            using CancellationTokenSource
                firstSource = new(),
                secondSource = new();
            TaskCompletionSource<string> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Mock<AsyncFilterDelegate> filter = new(MockBehavior.Strict);
            filter
                .Setup
                (
                    callback => callback(It.Is<FilterRequest>(request => request.CancellationToken == firstSource.Token))
                )
                .Returns
                (
                    new ValueTask<string>(pending.Task)
                );
            filter
                .Setup
                (
                    callback => callback(It.Is<FilterRequest>(request => request.CancellationToken == secondSource.Token))
                )
                .Returns
                (
                    new ValueTask<string>("success")
                );
            RenderOptions options = new RenderOptions()
                .WithFilter("gate", filter.Object);
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<EmptyModel>(":gate")
                .RenderDelegate!;
            using MemoryStream firstOutput = new(), secondOutput = new();

            Task first = render
            (
                new RenderRequest<EmptyModel>
                {
                    Output = firstOutput,
                    Model = EmptyModel.Instance,
                    CancellationToken = firstSource.Token
                },
                options
            )
            .AsTask();
            await render
            (
                new RenderRequest<EmptyModel>
                {
                    Output = secondOutput,
                    Model = EmptyModel.Instance,
                    CancellationToken = secondSource.Token
                },
                options
            )
            .ConfigureAwait(false);
#if NET10_0_OR_GREATER
            await firstSource.CancelAsync()
                .ConfigureAwait(false);
#else
            firstSource.Cancel();
#endif
            pending.SetResult("discarded");
            OperationCanceledException exception = Assert.ThrowsAsync<OperationCanceledException>(() => first)!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(firstSource.Token));
                    Assert.That(firstOutput.Length, Is.Zero);
                    Assert.That(System.Text.Encoding.UTF8.GetString(secondOutput.ToArray()), Is.EqualTo("success"));
                }
            );
        }

        [TestCase("p= cancellation.CanBeCanceled")]
        [TestCase("mixin panel()\n  p= cancellation.CanBeCanceled\n+panel()")]
        [TestCase("mixin panel()\n  block\n+panel()\n  p= cancellation.CanBeCanceled")]
        public static async Task RenderAsync_ShouldExposeInvocationTokenToTemplateCode(string template)
        {
            using CancellationTokenSource source = new();
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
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
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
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
