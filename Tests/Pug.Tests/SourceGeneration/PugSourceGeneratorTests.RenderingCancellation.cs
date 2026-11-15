/********************************************************************************
* PugSourceGeneratorTests.RenderingCancellation.cs                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis.Emit;
using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using TestUtilities;

    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        /// <summary>Compiles a generated catalog so tests invoke the actual emitted rendering delegate.</summary>
        private static AsyncRenderDelegate<EmptyModel> CreateCancellationRenderer(string template)
        {
            CreatePugDriver
            (
                new MemoryAdditionalText
                (
                    VirtualPath("Cancellation.pug"),
                    template
                )
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation("[assembly: Pug.PugTemplate(\"Cancellation.pug\", \"Page\")]")
                    .WithAssemblyName($"Pug.Cancellation.{Guid.NewGuid():N}"),
                out Microsoft.CodeAnalysis.Compilation augmented,
                out _
            );
            using MemoryStream assemblyStream = new();
            EmitResult emit = augmented.Emit(assemblyStream);
            Assert.That
            (
                emit.Success,
                Is.True,
                string.Join
                (
                    Environment.NewLine,
                    emit.Diagnostics.Where(static diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
                )
            );
            Assembly assembly = Assembly.Load
            (
                assemblyStream.ToArray()
            );
            return (AsyncRenderDelegate<EmptyModel>) assembly
                .GetType("Pug.Templates")!
                .GetProperty("Page")!
                .GetValue(null)!;
        }
        #endregion

        [Test]
        public static async Task GeneratedRenderAsync_ShouldRejectDefaultRequest()
        {
            AsyncRenderDelegate<EmptyModel> render = CreateCancellationRenderer("p text");

            ArgumentNullException? exception = await Assert.ThrowsTaskAsync<ArgumentNullException>
            (
                () => render(default, new RenderOptions()).AsTask()
            ).ConfigureAwait(false);

            Assert.That(exception!.ParamName, Is.EqualTo("__pug_request.Output"));
        }

        // A with initializer can populate only Output on a default struct, bypassing required-member checks.
        [Test]
        public static async Task GeneratedRenderAsync_ShouldRejectMissingModelBeforeUsingOutput()
        {
            AsyncRenderDelegate<EmptyModel> render = CreateCancellationRenderer("p text");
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
        public static async Task GeneratedRenderAsync_ShouldPreserveTemplateFailureWithCanceledToken()
        {
            AsyncRenderDelegate<EmptyModel> render = CreateCancellationRenderer("- throw new System.InvalidOperationException(\"template failure\");");
            CancellationToken token = new(true);
            using MemoryStream output = new();

            InvalidOperationException exception = (await Assert.ThrowsTaskAsync<InvalidOperationException>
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
            ).ConfigureAwait(false))!;

            Assert.That(exception.Message, Is.EqualTo("template failure"));
        }

        [TestCase("p= cancellation.CanBeCanceled")]
        [TestCase("mixin panel()\n  p= cancellation.CanBeCanceled\n+panel()")]
        [TestCase("mixin panel()\n  block\n+panel()\n  p= cancellation.CanBeCanceled")]
        public static async Task GeneratedRenderAsync_ShouldCaptureInvocationTokenInTemplateCode(string template)
        {
            AsyncRenderDelegate<EmptyModel> render = CreateCancellationRenderer(template);
            using CancellationTokenSource source = new();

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
        public static async Task GeneratedRenderAsync_ShouldForwardFilterCancellationAndDiscardBufferedOutput()
        {
            AsyncRenderDelegate<EmptyModel> render = CreateCancellationRenderer("p buffered\n:cancel");
            using CancellationTokenSource source = new();
            Mock<AsyncFilterDelegate> filter = new(MockBehavior.Strict);
            filter
                .Setup
                (
                    callback => callback(It.Is<FilterRequest>(request => request.CancellationToken == source.Token))
                )
                .Callback(source.Cancel)
                .Returns
                (
                    new ValueTask<string>("discarded")
                );
            RenderOptions options = new RenderOptions()
                .WithFilter("cancel", filter.Object);
            using MemoryStream output = new();

            OperationCanceledException exception = (await Assert.ThrowsTaskAsync<OperationCanceledException>
            (
                () => render
                (
                    new RenderRequest<EmptyModel>
                    {
                        Output = output,
                        Model = EmptyModel.Instance,
                        CancellationToken = source.Token
                    },
                    options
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
    }
}
