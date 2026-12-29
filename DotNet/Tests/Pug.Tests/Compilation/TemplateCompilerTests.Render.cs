/********************************************************************************
* TemplateCompilerTests.Render.cs                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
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
        private static ValueTask<string> RenderEntryAsync(Dictionary<string, string> sources)
        {
            TemplateCompiler compiler = new
            (
                CreateOptions(sources, out _)
            );
            CompilationResult<EmptyModel> result = compiler.CompileFile<EmptyModel>(c_entryFile);
            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            return result.RenderDelegate!.RenderStringAsync(EmptyModel.Instance, RenderOptions.Default);
        }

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

        [TestCase("\n\n  include Message")]
        [TestCase("\n  mixin message()\n    unless ok: p No\n  +message()")]
        [TestCase(": if ok\n  p Yes\n\nelse\n  p No")]
        [TestCase(": unless !ok: p Yes\nelse if !ok: p No")]
        [TestCase(": each (int item) in new int[0]\n  p= item\nelse\n  p No")]
        [TestCase(": if ok: if ok: p Yes\nelse: p Inner\nelse: p No")]
        [TestCase(": if ok: if ok: p Yes\nelse\n  p Inner\nelse: p No")]
        [TestCase(": if ok: each (int item) in new int[0]: p= item\nelse if !ok: p No")]
        public static async Task CompileFile_ShouldRenderCompleteInheritedMixin(string body)
        {
            Dictionary<string, string> sources = new()
            {
                [c_entryFile] = $"extends Layout\nmixin status(bool ok){body}\nblock content\n  +status(false)",
                ["Layout.pug"] = "main\n  block content",
                ["Message.pug"] = "p No"
            };

            string html = await RenderEntryAsync(sources).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<main><p>No</p></main>"));
        }

        [Test]
        public static async Task CompileFile_ShouldRenderInheritedMixinInXmlMode()
        {
            Dictionary<string, string> sources = new()
            {
                [c_entryFile] = "extends Layout\nmixin image()\n  img Body",
                ["Layout.pug"] = "doctype xml\n+image()"
            };

            string xml = await RenderEntryAsync(sources).ConfigureAwait(false);

            Assert.That(xml, Is.EqualTo("<?xml version=\"1.0\" encoding=\"utf-8\" ?><img>Body</img>"));
        }

        [TestCase("//- license")]
        [TestCase("//- license\nusing System")]
        public static async Task CompileFile_ShouldInferHtmlModeAfterSilentComment(string preamble)
        {
            Dictionary<string, string> sources = new()
            {
                [c_entryFile] = $"{preamble}\nhtml\n  input(disabled)"
            };

            string html = await RenderEntryAsync(sources).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<html><input disabled></html>"));
        }

        [Test]
        public static async Task CompileFile_ShouldInferHtmlModeWhenChildDeclaresMixin()
        {
            Dictionary<string, string> sources = new()
            {
                [c_entryFile] = "extends Layout\nmixin field()\n  input(disabled)\nblock content\n  +field()",
                ["Layout.pug"] = "html\n  body\n    img\n    block content"
            };

            string html = await RenderEntryAsync(sources).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<html><body><img><input disabled></body></html>"));
        }
    }
}
