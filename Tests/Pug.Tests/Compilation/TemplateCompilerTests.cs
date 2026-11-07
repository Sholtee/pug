/********************************************************************************
* TemplateCompilerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    [TestFixture]
    internal static partial class TemplateCompilerTests
    {
        #region Private
        private sealed class InaccessibleModel { }

        private static void WithTemporaryFile(string source, Action<string> test)
        {
            string path = Path.GetTempFileName();

            try
            {
                File.WriteAllText(path, source);
                test(path);
            }
            finally
            {
                File.Delete(path);
            }
        }
        #endregion

        [Test]
        public static void Compile_StreamShouldCompileAndLeaveSourceOpen()
        {
            TemplateCompiler compiler = new(TestCompilationOptions.Default);
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p Stream"));

            AsyncRenderDelegate<EmptyModel> render = compiler.Compile<EmptyModel>(source).RenderDelegate!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(render, Is.Not.Null);
                    Assert.That(source.CanRead, Is.True);
                }
            );
        }

        [Test]
        public static void Compile_ShouldPropagateCancellation([Values] EntryPoint entryPoint)
        {
            CancellationToken cancellationToken = new(canceled: true);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Returns(() => new StringReader("p Text"));
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p Text"));
            using StringReader reader = new("p Text");

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() =>
            {
                _ = entryPoint switch
                {
                    EntryPoint.Stream => compiler.Compile<EmptyModel>(source, cancellationToken: cancellationToken),
                    EntryPoint.File => compiler.CompileFile<EmptyModel>("Entry.pug", cancellationToken),
                    EntryPoint.Reader => compiler.Compile<EmptyModel>(reader, cancellationToken: cancellationToken),
                    _ => compiler.CompileText<EmptyModel>("p Text", cancellationToken: cancellationToken)
                };
            })!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static async Task CompileText_ShouldRenderWithModel()
        {
            CompilationResult<TemplateData> result = new TemplateCompiler(TestCompilationOptions.Default).CompileText<TemplateData>("p= ElementName");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That(await result.RenderDelegate!.RenderStringAsync(new TemplateData(), new RenderOptions()).ConfigureAwait(false), Is.EqualTo("<p>aside</p>"));
        }

        // The names deliberately reference missing variables; quoting keeps them literal.
        [TestCase("div(\"{...attributes}\"=\"literal\")", "<div {...attributes}=\"literal\"></div>")]
        [TestCase("div('{!...attributes}'=\"literal\")", "<div {!...attributes}=\"literal\"></div>")]
        [TestCase("div(\"{...attributes}\")", "<div {...attributes}=\"{...attributes}\"></div>")]
        [TestCase("p #[span('{!...attributes}')]", "<p><span {!...attributes}=\"{!...attributes}\"></span></p>")]
        public static async Task CompileText_ShouldRenderQuotedSpreadShapedAttributeName(string source, string expected)
        {
            CompilationResult<TemplateData> result = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<TemplateData>(source);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!
                    .RenderStringAsync
                    (
                        new TemplateData(),
                        new RenderOptions()
                    )
                    .ConfigureAwait(false),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static async Task CompileText_ShouldPreserveDoubledBracesInOrdinaryAttributeName()
        {
            CompilationResult<TemplateData> result = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<TemplateData>("div({{...attributes}})");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!
                    .RenderStringAsync
                    (
                        new TemplateData(),
                        new RenderOptions()
                    )
                    .ConfigureAwait(false),
                Is.EqualTo("<div {{...attributes}}=\"{{...attributes}}\"></div>")
            );
        }

        [Test]
        public static void RenderAsync_ShouldRejectDefaultRequest()
        {
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<EmptyModel>("p text")
                .RenderDelegate!;

            ArgumentNullException? exception = Assert.ThrowsAsync<ArgumentNullException>
            (
                () => render(default, new RenderOptions()).AsTask()
            );

            Assert.That(exception!.ParamName, Is.EqualTo("__pug_request.Output"));
        }

        [Test]
        public static void RenderAsync_ShouldAcceptEmptyRequest()
        {
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<EmptyModel>("p Discarded")
                .RenderDelegate!;

            Assert.DoesNotThrowAsync
            (
                () => render(RenderRequest.Empty, RenderOptions.Default).AsTask()
            );
        }

        [Test]
        public static async Task RenderAsync_ShouldUseCustomizedEmptyRequestOutput()
        {
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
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
        public static void RenderAsync_ShouldRejectMissingModelBeforeUsingOutput()
        {
            AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<EmptyModel>("p text")
                .RenderDelegate!;
            Mock<Stream> output = new(MockBehavior.Strict);
            RenderRequest<EmptyModel> request = default(RenderRequest<EmptyModel>) with { Output = output.Object };

            ArgumentNullException? exception = Assert.ThrowsAsync<ArgumentNullException>
            (
                () => render(request, new RenderOptions()).AsTask()
            );

            Assert.That(exception!.ParamName, Is.EqualTo("__pug_request.Model"));
            output.VerifyNoOtherCalls();
        }

        [Test]
        public static void RenderAsync_ShouldPropagateModelGetterFailureBeforeUsingOutput()
        {
            InvalidOperationException expected = new();
            Mock<IRenderCancellationModel> model = new();
            model
                .SetupGet(value => value.Work)
                .Throws(expected);
            AsyncRenderDelegate<IRenderCancellationModel> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<IRenderCancellationModel>("p text")
                .RenderDelegate!;
            Mock<Stream> output = new(MockBehavior.Strict);

            InvalidOperationException? actual = Assert.ThrowsAsync<InvalidOperationException>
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
            );

            Assert.That(actual, Is.SameAs(expected));
            output.VerifyNoOtherCalls();
        }

        [Test]
        public static async Task CompileText_ShouldRenderWithValueTypeModel()
        {
            AsyncRenderDelegate<int> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<int>("p Value")
                .RenderDelegate!;

            string html = await render.RenderStringAsync(0, new RenderOptions()).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>Value</p>"));
        }

        // KeyValuePair has no == operator, so model == null would fail to compile.
        // Casting the model to object for the null check allows this struct to
        // compile and render.
        [Test]
        public static async Task CompileText_ShouldRenderWithStructModelWithoutEqualityOperator()
        {
            AsyncRenderDelegate<KeyValuePair<string, int>> render = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<KeyValuePair<string, int>>("p= Value")
                .RenderDelegate!;

            string html = await render
                .RenderStringAsync
                (
                    new KeyValuePair<string, int>("answer", 42),
                    new RenderOptions()
                )
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>42</p>"));
        }

        [Test]
        public static async Task CompileText_ShouldUseExplicitAssemblyReferences()
        {
            const string c_source = "p= typeof(Pug.Compilation.Tests.TemplateData).Name";
            CompilationResult<EmptyModel> missingReference = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>(c_source);
            Assert.That(missingReference.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0234"));

            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    References = [typeof(TemplateData).Assembly]
                }
            );

            CompilationResult<EmptyModel> result = compiler.CompileText<EmptyModel>(c_source);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That(await result.RenderDelegate!.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false), Is.EqualTo("<p>TemplateData</p>"));
        }

        [Test]
        public static async Task CompileText_RepeatedCompilationShouldUseCurrentSource([Values] bool named)
        {
            TemplateCompiler compiler = new(TestCompilationOptions.Default);
            SourceDocument? document = named ? new("Template.pug") : null;

            Assert.That(compiler.CompileText<EmptyModel>("p First", document).IsSuccess, Is.True);

            AsyncRenderDelegate<EmptyModel> render = compiler.CompileText<EmptyModel>("p Second", document).RenderDelegate!;

            string actual = await render.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false);

            Assert.That(actual, Is.EqualTo("<p>Second</p>"));
        }

        [Test]
        public static void CompileText_CustomAssemblyLoaderShouldReceiveModelAssemblyAndCompleteImage()
        {
            Mock<IAssemblyLoader> loader = CreateLoaderMock();
            loader
                .Setup
                (
                    instance => instance.Load
                    (
                        typeof(TemplateData).Assembly,
                        It.Is<Stream>(image => image.Position == 0 && image.Length > 0)
                    )
                )
                .Returns
                (
                    (Assembly context, Stream image) => TestCompilationOptions.Default.AssemblyLoader.Load(context, image)
                );
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    AssemblyLoader = loader.Object
                }
            );

            compiler.CompileText<TemplateData>("p Text");

            loader.Verify
            (
                instance => instance.Load(It.IsAny<Assembly>(), It.IsAny<Stream>()),
                Times.Once
            );
        }

        [Test]
        public static void GetDiagnosticsText_CustomAssemblyLoaderShouldResolveTransitiveDependenciesUsingTheirReferencingAssemblies()
        {
            Mock<IAssemblyLoader> loader = CreateLoaderMock();
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    AssemblyLoader = loader.Object
                }
            );

            compiler.GetDiagnosticsText<TemplateData>("p Text");

            loader.Verify
            (
                instance => instance.Resolve(typeof(TemplateData).Assembly, It.Is<AssemblyName>(name => name.Name == "Moq")),
                Times.Once
            );
            loader.Verify
            (
                instance => instance.Resolve(typeof(Mock).Assembly, It.Is<AssemblyName>(name => name.Name == "Castle.Core")),
                Times.Once
            );
        }

        // Emission succeeds before the configured loader throws, so the original loading exception
        // must reach the caller rather than being converted into template diagnostics.
        [Test]
        public static void CompileText_ShouldPropagateAssemblyLoadFailure()
        {
            FileLoadException expected = new("Image unavailable");
            Mock<IAssemblyLoader> loader = CreateLoaderMock();
            loader.Setup(instance => instance.Load(It.IsAny<Assembly>(), It.IsAny<Stream>())).Throws(expected);
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { AssemblyLoader = loader.Object });

            FileLoadException actual = Assert.Throws<FileLoadException>(() => compiler.CompileText<EmptyModel>("p Text"))!;

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public static void CompileFile_ShouldCompile()
        {
            WithTemporaryFile
            (
                "p File",
                path =>
                {
                    AsyncRenderDelegate<EmptyModel> render = new TemplateCompiler(TestCompilationOptions.Default).CompileFile<EmptyModel>(path).RenderDelegate!;

                    Assert.That(render, Is.Not.Null);
                }
            );
        }

        [Test]
        public static void CompileFile_RepeatedCompilationShouldLoadDistinctAssemblies()
        {
            WithTemporaryFile
            (
                "p File",
                path =>
                {
                    TemplateCompiler compiler = new(TestCompilationOptions.Default);

                    AsyncRenderDelegate<TemplateData>
                        first = compiler.CompileFile<TemplateData>(path).RenderDelegate!,
                        second = compiler.CompileFile<TemplateData>(path).RenderDelegate!;

                    Assert.That(second.Method.DeclaringType!.Assembly, Is.Not.SameAs(first.Method.DeclaringType!.Assembly));
                }
            );
        }
    }
}
