/********************************************************************************
* RenderBatchTests.RenderAsync.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Pug.Compiler.Tests
{
    using Compilation;

    internal sealed partial class RenderBatchTests
    {
        #region Private
        private Mock<AsyncRenderDelegate<T>> SetUpRenderer<T>(CancellationToken token) where T : notnull
        {
            Mock<AsyncRenderDelegate<T>> renderer = new(MockBehavior.Strict);
            _compiler
                .Setup
                (
                    compiler => compiler.Compile<T>
                    (
                        It.IsAny<TextReader>(),
                        It.IsAny<SourceDocument>(),
                        token
                    )
                )
                .Returns
                (
                    new CompilationResult<T>([], renderer.Object)
                );
            return renderer;
        }

        private async Task AssertPartialRenderPreservesOutputAsync(Func<CancellationToken, ValueTask> afterWrite, IResolveConstraint expectedException, CancellationToken cancellationToken)
        {
            const string c_previousOutput = "previous output";
            RenderBatch batch = Plan();
            string destination = Path.Combine(_workspace.FullName, "page.html");
            await File.WriteAllTextAsync(destination, c_previousOutput, cancellationToken).ConfigureAwait(false);

            SetUpRenderer<EmptyModel>(cancellationToken)
                .Setup
                (
                    render => render
                    (
                        It.IsAny<RenderRequest<EmptyModel>>(),
                        RenderOptions.Default
                    )
                )
                .Returns<RenderRequest<EmptyModel>, RenderOptions>
                (
                    (request, _) =>
                    {
                        request.Output.WriteByte(42);
                        return afterWrite(request.CancellationToken);
                    }
                );

            await Assert
                .ThrowsAsync
                (
                    expectedException,
                    () => batch.RenderAsync(_compiler.Object, RenderOptions.Default, cancellationToken)
                )
                .ConfigureAwait(false);

            Assert.That
            (
                await File.ReadAllTextAsync(destination, CancellationToken.None).ConfigureAwait(false),
                Is.EqualTo(c_previousOutput)
            );
        }
        #endregion

        [Test]
        public async Task RenderAsync_ShouldPropagateCompilationCancellation()
        {
            RenderBatch batch = Plan();

            using CancellationTokenSource cancellation = new();
            OperationCanceledException expected = new(cancellation.Token);
            _compiler
                .Setup
                (
                    compiler => compiler.Compile<EmptyModel>
                    (
                        It.IsAny<TextReader>(),
                        It.IsAny<SourceDocument>(),
                        cancellation.Token
                    )
                )
                .Callback(cancellation.Cancel)
                .Throws(expected);

            OperationCanceledException? error = await Assert
                .CatchAsync<OperationCanceledException>
                (
                    () => batch.RenderAsync(_compiler.Object, RenderOptions.Default, cancellation.Token)
                )
                .ConfigureAwait(false);

            Assert.That(error, Is.SameAs(expected));
        }

        [Test]
        public async Task RenderAsync_ShouldStopBeforeTheNextJob()
        {
            string next = Path.Combine(_workspace.FullName, "next.pug");
            await File.WriteAllTextAsync(next, "").ConfigureAwait(false);

            RenderBatch batch = Plan("--template", next);

            using CancellationTokenSource cancellation = new();

            Mock<AsyncRenderDelegate<EmptyModel>> renderer = SetUpRenderer<EmptyModel>(cancellation.Token);
            renderer
                .Setup
                (
                    render => render
                    (
                        It.Is<RenderRequest<EmptyModel>>(request => request.CancellationToken == cancellation.Token),
                        RenderOptions.Default
                    )
                )
                .Callback(cancellation.Cancel)
                .Returns(ValueTask.CompletedTask);

            OperationCanceledException? error = await Assert
                .CatchAsync<OperationCanceledException>
                (
                    () => batch.RenderAsync(_compiler.Object, RenderOptions.Default, cancellation.Token)
                )
                .ConfigureAwait(false);

            Assert.That(error!.CancellationToken, Is.EqualTo(cancellation.Token));
            Assert.That(File.Exists(Path.Combine(_workspace.FullName, "page.html")), Is.True);
            Assert.That(File.Exists(Path.Combine(_workspace.FullName, "next.html")), Is.False);
        }

        // The renderer writes to an in-memory buffer. RenderBatch writes the destination only after
        // rendering succeeds, so canceling after the first byte leaves the previous file intact.
        [Test]
        public async Task RenderAsync_ShouldPreserveExistingOutputWhenRenderingIsCanceled()
        {
            using CancellationTokenSource cancellation = new();
            await AssertPartialRenderPreservesOutputAsync
            (
                async token =>
                {
                    await cancellation.CancelAsync().ConfigureAwait(false);
                    await ValueTask.FromCanceled(token).ConfigureAwait(false);
                },
                Is
                    .InstanceOf<OperationCanceledException>()
                    .With
                    .Property(nameof(OperationCanceledException.CancellationToken))
                    .EqualTo(cancellation.Token),
                cancellation.Token
            ).ConfigureAwait(false);
        }

        [TestCase(TypeArgs = [typeof(EmptyModel)])]
        [TestCase("--model-json", "{}", TypeArgs = [typeof(JsonModel)])]
        public async Task RenderAsync_ShouldCompileARepeatedTemplateOnlyOnce<T>(string[] modelArguments) where T : notnull
        {
            RenderBatch batch = Plan
            (
                [.. modelArguments, "--name", "first", "--template", Template, .. modelArguments]
            );

            RenderOptions options = RenderOptions.Default with { PrettyPrint = true };
            Mock<AsyncRenderDelegate<T>> renderer = SetUpRenderer<T>(CancellationToken.None);
            renderer
                .Setup
                (
                    render => render
                    (
                        It.IsAny<RenderRequest<T>>(),
                        options
                    )
                )
                .Returns(ValueTask.CompletedTask);

            await batch.RenderAsync(_compiler.Object, options, CancellationToken.None).ConfigureAwait(false);

            _compiler.Verify
            (
                compiler => compiler.Compile<T>
                (
                    It.IsAny<TextReader>(),
                    It.IsAny<SourceDocument>(),
                    CancellationToken.None
                ),
                Times.Once()
            );
            renderer.Verify
            (
                render => render
                (
                    It.IsAny<RenderRequest<T>>(),
                    options
                ),
                Times.Exactly(2)
            );
        }

        [Test]
        public async Task RenderAsync_ShouldReportCompilationDiagnosticsForTheFailingTemplate()
        {
            await File.WriteAllTextAsync(Template, "p= MissingValue").ConfigureAwait(false);
            using StringWriter diagnostics = new(CultureInfo.InvariantCulture);

            RenderBatch batch = PlanBatch(_workspace.FullName, _workspace.FullName, diagnostics, "--template", Template);

            InvalidOperationException? error = await Assert
                .ThrowsAsync<InvalidOperationException>
                (
                    () => batch.RenderAsync
                    (
                        new TemplateCompiler(CompilationOptions.Default),
                        RenderOptions.Default,
                        CancellationToken.None
                    )
                )
                .ConfigureAwait(false);

            Assert.That(error!.Message, Does.Contain(Template));
            Assert.That(diagnostics.ToString(), Does.Contain(Template).And.Contain("CS0103").And.Contain("MissingValue"));
        }

        [Test]
        public Task RenderAsync_ShouldPreserveExistingOutputWhenRenderingFails()
        {
            IOException failure = new("Failed after writing {data}.");
            return AssertPartialRenderPreservesOutputAsync
            (
                _ => ValueTask.FromException(failure),
                Is
                    .TypeOf<InvalidOperationException>()
                    .With
                    .Message
                    .Matches
                    (
                        Does.Contain(Template).And.Contain(failure.Message)
                    ),
                CancellationToken.None
            );
        }

        [Test]
        public async Task RenderAsync_ShouldIdentifyTheTemplateWhenAModelFileIsMissing()
        {
            string missing = Path.Combine(_workspace.FullName, "missing.json");
            RenderBatch batch = Plan("--model-file", missing);

            Mock<AsyncRenderDelegate<JsonModel>> renderer = SetUpRenderer<JsonModel>(CancellationToken.None);

            InvalidOperationException? error = await Assert
                .ThrowsAsync<InvalidOperationException>
                (
                    () => batch.RenderAsync(_compiler.Object, RenderOptions.Default, CancellationToken.None)
                )
                .ConfigureAwait(false);

            Assert.That(error!.Message, Does.Contain(Template).And.Contain(missing));
            renderer.VerifyNoOtherCalls();
        }
    }
}
