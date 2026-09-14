/********************************************************************************
* TemplateCompilerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    [TestFixture]
    internal static class TemplateCompilerTests
    {
        #region Private
        private sealed class TrackingCompiledAssemblyLoader : ICompiledAssemblyLoader
        {
            private readonly ICompiledAssemblyLoader _inner = TestCompilationOptions.Default.AssemblyLoader;

            /// <inheritdoc/>
            public Assembly? Find(Assembly contextAssembly, string typeName) => _inner.Find(contextAssembly, typeName);

            /// <inheritdoc/>
            public Assembly Load(Assembly contextAssembly, Stream assemblyImage)
            {
                ContextAssembly = contextAssembly;
                ImagePosition = assemblyImage.Position;

                return _inner.Load(contextAssembly, assemblyImage);
            }

            public Assembly? ContextAssembly { get; private set; }

            public long? ImagePosition { get; private set; }
        }
        #endregion

        [Test]
        public static async Task Compile_StreamShouldRenderAndLeaveSourceOpen()
        {
            CompilationOptions options = TestCompilationOptions.Default with
            {
                References = [typeof(TemplateCompilerTests).Assembly]
            };
            TemplateCompiler compiler = new(options);
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p Stream"));
            using MemoryStream output = new();

            RenderDelegate render = compiler.Compile(source);
            await render(output, new Options()).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Stream</p>"));
                    Assert.That(source.CanRead, Is.True);
                }
            );
        }

        [Test]
        public static async Task Compile_GenericStreamShouldRenderDataAndLeaveSourceOpen()
        {
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p= ElementName"));
            using MemoryStream output = new();

            RenderDelegate<TemplateData> render = new TemplateCompiler(TestCompilationOptions.Default).Compile<TemplateData>(source);
            await render(output, new Options<TemplateData> { Data = new TemplateData() }).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>aside</p>"));
                    Assert.That(source.CanRead, Is.True);
                }
            );
        }

        [Test]
        public static async Task CompileText_ShouldRender()
        {
            RenderDelegate render = new TemplateCompiler(TestCompilationOptions.Default).CompileText("p Text");
            using MemoryStream output = new();

            await render(output, new Options()).ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Text</p>"));
        }

        [Test]
        public static void CompileText_CanceledTokenShouldStopCompilation()
        {
            CancellationToken cancellationToken = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => new TemplateCompiler(TestCompilationOptions.Default).CompileText("p Text", cancellationToken: cancellationToken)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static async Task CompileText_GenericShouldRenderData()
        {
            RenderDelegate<TemplateData> render = new TemplateCompiler(TestCompilationOptions.Default).CompileText<TemplateData>("p= ElementName");
            using MemoryStream output = new();

            await render(output, new Options<TemplateData> { Data = new TemplateData() }).ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>aside</p>"));
        }

        [Test]
        public static async Task CompileText_ReuseNamedRenderersShouldCompileAnonymousTemplatesIndependently()
        {
            CompilationOptions options = TestCompilationOptions.Default with
            {
                ReuseNamedRenderers = true
            };

            _ = new TemplateCompiler(options).CompileText("p First");
            RenderDelegate render = new TemplateCompiler(options).CompileText("p Second");
            using MemoryStream output = new();

            await render(output, new Options()).ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Second</p>"));
        }

        [Test]
        public static void CompileText_CustomAssemblyLoaderShouldReceiveModelAssemblyAndCompleteImage()
        {
            TrackingCompiledAssemblyLoader loader = new();
            CompilationOptions options = TestCompilationOptions.Default with
            {
                AssemblyLoader = loader
            };

            _ = new TemplateCompiler(options).CompileText<TemplateData>("p Text");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(loader.ContextAssembly, Is.SameAs(typeof(TemplateData).Assembly));
                    Assert.That(loader.ImagePosition, Is.Zero);
                }
            );
        }

        [Test]
        public static async Task CompileFile_ShouldRender()
        {
            string path = Path.GetTempFileName();

            try
            {
                using (StreamWriter writer = File.CreateText(path))
                    await writer.WriteAsync("p File").ConfigureAwait(false);

                RenderDelegate render = new TemplateCompiler(TestCompilationOptions.Default).CompileFile(path);
                using MemoryStream output = new();

                await render(output, new Options()).ConfigureAwait(false);

                Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>File</p>"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public static async Task CompileFile_GenericShouldRenderData()
        {
            string path = Path.GetTempFileName();

            try
            {
                using (StreamWriter writer = File.CreateText(path))
                    await writer.WriteAsync("p= ElementName").ConfigureAwait(false);

                RenderDelegate<TemplateData> render = new TemplateCompiler(TestCompilationOptions.Default).CompileFile<TemplateData>(path);
                using MemoryStream output = new();

                await render(output, new Options<TemplateData> { Data = new TemplateData() }).ConfigureAwait(false);

                Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>aside</p>"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public static async Task CompileFile_ReuseNamedRenderersShouldReuseFirstRendererAcrossCompilerInstances()
        {
            string path = Path.GetTempFileName();

            try
            {
                using (StreamWriter writer = File.CreateText(path))
                    await writer.WriteAsync("p First").ConfigureAwait(false);

                CompilationOptions options = TestCompilationOptions.Default with
                {
                    ReuseNamedRenderers = true
                };

                _ = new TemplateCompiler(options).CompileFile(path);

                using (StreamWriter writer = File.CreateText(path))
                    await writer.WriteAsync("p Second").ConfigureAwait(false);

                RenderDelegate render = new TemplateCompiler(options).CompileFile(path);
                using MemoryStream output = new();

                await render(output, new Options()).ConfigureAwait(false);

                Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>First</p>"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public static async Task CompileFile_DisabledReuseNamedRenderersShouldCompileUpdatedSource()
        {
            string path = Path.GetTempFileName();

            try
            {
                using (StreamWriter writer = File.CreateText(path))
                    await writer.WriteAsync("p First").ConfigureAwait(false);

                CompilationOptions options = TestCompilationOptions.Default with
                {
                    ReuseNamedRenderers = false
                };

                _ = new TemplateCompiler(options).CompileFile(path);

                using (StreamWriter writer = File.CreateText(path))
                    await writer.WriteAsync("p Second").ConfigureAwait(false);

                RenderDelegate render = new TemplateCompiler(options).CompileFile(path);
                using MemoryStream output = new();

                await render(output, new Options()).ConfigureAwait(false);

                Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Second</p>"));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
