/********************************************************************************
* RenderBatchTests.RenderAsync.cs                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Pug.Tooling.Cli.Tests
{
    using Compilation;
    using Properties;

    internal sealed partial class RenderBatchTests
    {
        #region Private
        private Mock<AsyncRenderDelegate<T>> SetUpRenderer<T>(CancellationToken token, SourceDocument? entry = null, params Diagnostic[] diagnostics) where T : notnull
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
                    new CompilationResult<T>(diagnostics, renderer.Object, entry)
                );
            return renderer;
        }

        private async Task AssertSvgCollisionAsync(RenderBatch batch, params string[] errors)
        {
            string expected = string.Join(Environment.NewLine, errors);
            TemplateCompiler compiler = new
            (
                CompilationOptions.Default with
                {
                    SourceFactory = static _ => new StringReader("svg")
                }
            );

            await Assert
                .ThrowsAsync
                (
                    Is.TypeOf<InvalidOperationException>().With.Message.EqualTo(expected),
                    () => batch.RenderAsync(compiler, RenderOptions.Default, default)
                )
                .ConfigureAwait(false);

            _flushOutput.VerifyNoOtherCalls();
        }

        private async Task AssertPartialRenderIsNotFlushedAsync(Func<CancellationToken, ValueTask> afterWrite, IResolveConstraint expectedException, CancellationToken cancellationToken)
        {
            RenderBatch batch = Plan();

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

            _flushOutput.VerifyNoOtherCalls();
        }
        #endregion

        [TestCase("svg\n  img", "page.svg", "<svg><img/></svg>")]
        [TestCase("| #[svg: circle]", "page.svg", "<svg><circle></circle></svg>")]
        [TestCase("plist: dict", "page.plist", "<plist><dict></dict></plist>")]
        [TestCase("doctype xml\nplist", "page.plist", "<?xml version=\"1.0\" encoding=\"utf-8\" ?><plist></plist>")]
        [TestCase("doctype xml\nsvg\n  img", "page.svg", "<?xml version=\"1.0\" encoding=\"utf-8\" ?><svg><img></img></svg>")]
        [TestCase("doctype xml\nfeed", "page.xml", "<?xml version=\"1.0\" encoding=\"utf-8\" ?><feed></feed>")]
        public async Task RenderAsync_ShouldInferTheLayoutExtensionWithoutChangingMarkup(string layout, string filename, string markup)
        {
            TemplateCompiler compiler = new
            (
                CompilationOptions.Default with
                {
                    SourceFactory = document => new StringReader(document.FilePath == Template ? "extends layout.pug" : layout)
                }
            );

            await Plan("--name", "page.html", "--template", Template)
                .RenderAsync(compiler, RenderOptions.Default, default)
                .ConfigureAwait(false);

            VerifyOutput(Root, filename, markup);
            VerifyOutput(Root, "page.html", markup);
            _flushOutput.VerifyNoOtherCalls();
        }

        [TestCase("page.pug")]
        [TestCase("page.pug", "--name", "PAGE.SVG")]
        [TestCase("page.svg/other.pug")]
        public async Task RenderAsync_ShouldRejectConflictingOutputPathsBeforeWriting(string otherTemplate, params string[] arguments)
        {
            RenderBatch batch = Plan
            (
                [
                    .. arguments,
                    "--template",
                    Path.Combine(Root, otherTemplate)
                ]
            );
            string
                destination = Path.Combine(Root, "page.svg"),
                expected = string.Format(Resources.Culture, Resources.OutputCollision, destination);

            await AssertSvgCollisionAsync(batch, expected).ConfigureAwait(false);
        }

        // other.svg is planned first, but page.svg collides twice before other.svg collides.
        [Test]
        public async Task RenderAsync_ShouldReportEachDuplicatePathOnceInCollisionOrder()
        {
            RenderBatch batch = Plan
            (
                "--model-json", "{}", "--name", "other",
                "--model-json", "{}",
                "--model-json", "{}",
                "--model-json", "{}", "--name", "PAGE.SVG",
                "--template", Path.Combine(Root, "other.pug")
            );
            string
                page = Path.Combine(Root, "page.svg"),
                other = Path.Combine(Root, "other.svg");

            await AssertSvgCollisionAsync
            (
                batch,
                string.Format(Resources.Culture, Resources.OutputCollision, page),
                string.Format(Resources.Culture, Resources.OutputCollision, other)
            )
            .ConfigureAwait(false);
        }

        // The second template either overwrites itself or is the first job's destination.
        [TestCase("first.svg")]
        [TestCase("page.svg", "--name", "copy")]
        [TestCase("PAGE.SVG", "--name", "copy")]
        public async Task RenderAsync_ShouldRejectOutputsMatchingAnyTemplateBeforeWriting(string firstName, params string[] arguments)
        {
            string
                template = Path.Combine(Root, "page.svg"),
                expected = string.Format(Resources.Culture, Resources.TemplateOutputCollision, template);
            RenderBatch batch = Plan
            (
                ["--name", firstName, "--template", template, .. arguments]
            );

            await AssertSvgCollisionAsync(batch, expected).ConfigureAwait(false);
        }

        // card.pug shares page.svg with the first job, but it is still an input template.
        [Test]
        public async Task RenderAsync_ShouldReportAllOutputConflictsTogether()
        {
            string
                page = Path.Combine(Root, "page.svg"),
                card = Path.Combine(Root, "card.pug"),
                directory = Path.Combine(Root, "v1.0");
            RenderBatch batch = Plan
            (
                "--template", card, "--name", "page.svg",
                "--template", Template, "--name", "CARD.PUG",
                "--template", Template, "--name", "v1.0",
                "--template", Path.Combine(directory, "item.pug")
            );

            await AssertSvgCollisionAsync
            (
                batch,
                string.Format(Resources.Culture, Resources.OutputCollision, page),
                string.Format(Resources.Culture, Resources.TemplateOutputCollision, card),
                string.Format(Resources.Culture, Resources.OutputCollision, directory)
            )
            .ConfigureAwait(false);
        }

        [Test]
        public async Task RenderAsync_ShouldReportEachOverwrittenTemplateOnce()
        {
            string card = Path.Combine(Root, "card.pug");
            RenderBatch batch = Plan("--name", "page.pug", "--template", Template, "--name", "card.pug", "--template", card);

            await AssertSvgCollisionAsync
            (
                batch,
                string.Format(Resources.Culture, Resources.TemplateOutputCollision, Template),
                string.Format(Resources.Culture, Resources.TemplateOutputCollision, card)
            )
            .ConfigureAwait(false);
        }

        [Test]
        public async Task RenderAsync_ShouldReportAnOverwriteAtADuplicateDestination()
        {
            RenderBatch batch = Plan("--name", "page.pug", "--template", Template, "--name", "page.pug");

            await AssertSvgCollisionAsync
            (
                batch,
                string.Format(Resources.Culture, Resources.OutputCollision, Template),
                string.Format(Resources.Culture, Resources.TemplateOutputCollision, Template)
            )
            .ConfigureAwait(false);
        }

        [Test]
        public async Task RenderAsync_ShouldReportCompilationFailureBeforeAnEarlierOutputCollision()
        {
            string invalid = Path.Combine(Root, "invalid.pug");
            RenderBatch batch = Plan("--template", Template, "--template", invalid);
            TemplateCompiler compiler = new
            (
                CompilationOptions.Default with
                {
                    SourceFactory = document => new StringReader(document.FilePath == invalid ? "p= MissingValue" : "svg")
                }
            );

            await Assert
                .ThrowsAsync
                (
                    Is.TypeOf<InvalidOperationException>().With.Message.EqualTo($"{invalid}: {Resources.CompilationFailed}"),
                    () => batch.RenderAsync(compiler, RenderOptions.Default, default)
                )
                .ConfigureAwait(false);

            _flushOutput.VerifyNoOtherCalls();
        }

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
            string next = Path.Combine(Root, "next.pug");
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
            VerifyOutput(Root, "page.html", "");
            _flushOutput.VerifyNoOtherCalls();
        }

        [Test]
        public async Task RenderAsync_ShouldSkipFlushingWhenRenderingIsCanceled()
        {
            using CancellationTokenSource cancellation = new();
            await AssertPartialRenderIsNotFlushedAsync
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
        public async Task RenderAsync_ShouldCompileARepeatedTemplateOnlyOnce<T>(params string[] modelArguments) where T : notnull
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
            using StringWriter diagnostics = new(CultureInfo.InvariantCulture);

            RenderBatch batch = PlanBatch(Root, Root, diagnostics, "--template", Template);

            TemplateCompiler compiler = new
            (
                CompilationOptions.Default with
                {
                    SourceFactory = static _ => new StringReader("p= MissingValue")
                }
            );
            InvalidOperationException? error = await Assert
                .ThrowsAsync<InvalidOperationException>
                (
                    () => batch.RenderAsync(compiler, RenderOptions.Default, CancellationToken.None)
                )
                .ConfigureAwait(false);

            string messages = diagnostics.ToString();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error!.Message, Does.Contain(Template));
                    Assert.That
                    (
                        messages,
                        Does.StartWith
                        (
                            $"{Spinner.FailureMarker} Compiling '{Template}'{diagnostics.NewLine}" +
                            $"    - {Template}(1,4): Error CS0103:"
                        ).And.Contain("MissingValue")
                    );
                }
            );
        }

        // A warning without a line or column uses its source document's path.
        // If the warning has no document, the CLI uses the entry template name.
        [TestCase("partial.pug", "/templates/partial.pug", "/templates/partial.pug")]
        [TestCase(null, null, "entry.pug")]
        public async Task RenderAsync_ShouldReportUnlocatedWarnings(string? documentName, string? filePath, string expectedPath)
        {
            using StringWriter output = new(CultureInfo.InvariantCulture);

            SourceDocument? document = documentName is null ? null : new SourceDocument(documentName, filePath);
            Mock<AsyncRenderDelegate<EmptyModel>> renderer = SetUpRenderer<EmptyModel>
            (
                CancellationToken.None,
                new SourceDocument("entry.pug"),
                new Diagnostic("CS0168", "Unused variable", DiagnosticSeverity.Warning, Document: document)
            );
            renderer
                .Setup
                (
                    render => render
                    (
                        It.IsAny<RenderRequest<EmptyModel>>(),
                        RenderOptions.Default
                    )
                )
                .Returns(ValueTask.CompletedTask);

            await PlanBatch(Root, Root, output, "--template", Template)
                .RenderAsync(_compiler.Object, RenderOptions.Default, CancellationToken.None)
                .ConfigureAwait(false);

            Assert.That
            (
                output.ToString(),
                Does.StartWith
                (
                    $"{Spinner.SuccessMarker} Compiling '{Template}'{output.NewLine}" +
                    $"    - {expectedPath}: Warning CS0168: Unused variable{output.NewLine}"
                )
            );
        }

        [Test]
        public Task RenderAsync_ShouldSkipFlushingWhenRenderingFails()
        {
            IOException failure = new("Failed after writing {data}.");
            return AssertPartialRenderIsNotFlushedAsync
            (
                _ => ValueTask.FromException(failure),
                Is
                    .TypeOf<InvalidOperationException>()
                    .With
                    .Message
                    .EqualTo($"{Template}: {failure.Message}"),
                CancellationToken.None
            );
        }

        [Test]
        public async Task RenderAsync_ShouldIdentifyTheTemplateWhenAModelFileIsMissing()
        {
            string missing = Path.Combine(Root, "missing.json");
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
