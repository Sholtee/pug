/********************************************************************************
* TemplateCompilerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Concurrent;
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
    internal static partial class TemplateCompilerTests
    {
        #region Private
        private sealed class TrackingAssemblyLoader : IAssemblyLoader
        {
            private readonly IAssemblyLoader _inner = TestCompilationOptions.Default.AssemblyLoader;

            /// <inheritdoc/>
            public Assembly Resolve(Assembly contextAssembly, AssemblyName assemblyName)
            {
                Resolutions.Enqueue((contextAssembly, assemblyName));
                return _inner.Resolve(contextAssembly, assemblyName);
            }

            /// <inheritdoc/>
            public Assembly Load(Assembly contextAssembly, Stream assemblyImage)
            {
                ContextAssembly = contextAssembly;
                ImagePosition = assemblyImage.Position;

                return _inner.Load(contextAssembly, assemblyImage);
            }

            public Assembly? ContextAssembly { get; private set; }

            public long? ImagePosition { get; private set; }

            public ConcurrentQueue<(Assembly Context, AssemblyName Name)> Resolutions { get; } = new();
        }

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
            CompilationOptions options = TestCompilationOptions.Default with
            {
                References = [typeof(TemplateCompilerTests).Assembly]
            };
            TemplateCompiler compiler = new(options);
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p Stream"));

            RenderDelegate render = compiler.Compile(source);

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
        public static void Compile_GenericStreamShouldCompileAndLeaveSourceOpen()
        {
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p= ElementName"));

            RenderDelegate<TemplateData> render = new TemplateCompiler(TestCompilationOptions.Default).Compile<TemplateData>(source);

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
        public static void CompileText_ShouldCompile()
        {
            RenderDelegate render = new TemplateCompiler(TestCompilationOptions.Default).CompileText("p Text");

            Assert.That(render, Is.Not.Null);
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
        public static void CompileText_GenericShouldCompile()
        {
            RenderDelegate<TemplateData> render = new TemplateCompiler(TestCompilationOptions.Default).CompileText<TemplateData>("p= ElementName");

            Assert.That(render, Is.Not.Null);
        }

        [Test]
        public static async Task CompileText_RepeatedCompilationShouldUseCurrentSource([Values] bool named, [Values] bool reuseCompiler)
        {
            TemplateCompiler compiler = new(TestCompilationOptions.Default);
            SourceDocument? document = named ? new("Template.pug") : null;

            _ = compiler.CompileText("p First", document);

            RenderDelegate render = (reuseCompiler ? compiler : new TemplateCompiler(TestCompilationOptions.Default)).CompileText("p Second", document);

            using MemoryStream output = new();
            await render(output, new RenderingOptions()).ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<p>Second</p>"));
        }

        [Test]
        public static void CompileText_CustomAssemblyLoaderShouldReceiveModelAssemblyAndCompleteImage()
        {
            TrackingAssemblyLoader loader = new();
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
        public static void CompileText_CustomAssemblyLoaderShouldResolveTransitiveDependenciesUsingTheirReferencingAssemblies()
        {
            TrackingAssemblyLoader loader = new();
            CompilationOptions options = TestCompilationOptions.Default with
            {
                AssemblyLoader = loader
            };

            _ = new TemplateCompiler(options).CompileText<TemplateData>("p Text");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        loader.Resolutions,
                        Has.Some.Matches<(Assembly Context, AssemblyName Name)>
                        (
                            resolution => ReferenceEquals(resolution.Context, typeof(TemplateData).Assembly) && resolution.Name.Name == "Moq"
                        )
                    );
                    Assert.That
                    (
                        loader.Resolutions,
                        Has.Some.Matches<(Assembly Context, AssemblyName Name)>
                        (
                            resolution => ReferenceEquals(resolution.Context, typeof(Moq.Mock).Assembly) && resolution.Name.Name == "Castle.Core"
                        )
                    );
                }
            );
        }

        [Test]
        public static void CompileFile_ShouldCompile()
        {
            WithTemporaryFile
            (
                "p File",
                path =>
                {
                    RenderDelegate render = new TemplateCompiler(TestCompilationOptions.Default).CompileFile(path);

                    Assert.That(render, Is.Not.Null);
                }
            );
        }

        [Test]
        public static void CompileFile_GenericShouldCompile()
        {
            WithTemporaryFile
            (
                "p= ElementName",
                path =>
                {
                    RenderDelegate<TemplateData> render = new TemplateCompiler(TestCompilationOptions.Default).CompileFile<TemplateData>(path);

                    Assert.That(render, Is.Not.Null);
                }
            );
        }

        [Test]
        public static void CompileFile_RepeatedCompilationShouldLoadDistinctAssemblies([Values] bool reuseCompiler)
        {
            WithTemporaryFile
            (
                "p File",
                path =>
                {
                    TemplateCompiler compiler = new(TestCompilationOptions.Default);

                    RenderDelegate<TemplateData>
                        first = compiler.CompileFile<TemplateData>(path),
                        second = (reuseCompiler ? compiler : new TemplateCompiler(TestCompilationOptions.Default)).CompileFile<TemplateData>(path);

                    Assert.That(second.Method.DeclaringType!.Assembly, Is.Not.SameAs(first.Method.DeclaringType!.Assembly));
                }
            );
        }
    }
}
