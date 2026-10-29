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

using Moq;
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

            AsyncRenderDelegate render = compiler.Compile(source).RenderDelegate!;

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

            AsyncRenderDelegate<TemplateData> render = new TemplateCompiler(TestCompilationOptions.Default).Compile<TemplateData>(source).RenderDelegate!;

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
            AsyncRenderDelegate render = new TemplateCompiler(TestCompilationOptions.Default).CompileText("p Text").RenderDelegate!;

            Assert.That(render, Is.Not.Null);
        }

        [Test]
        public static void Compile_ShouldPropagateCancellation([Values] EntryPoint entryPoint, [Values] bool generic)
        {
            CancellationToken cancellationToken = new(canceled: true);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Returns(() => new StringReader("p Text"));
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p Text"));
            using StringReader reader = new("p Text");

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() =>
            {
                _ = (entryPoint, generic) switch
                {
                    (EntryPoint.Stream, true) => (TemplateDiagnostics) compiler.Compile<TemplateData>(source, cancellationToken: cancellationToken),
                    (EntryPoint.Stream, false) => compiler.Compile(source, cancellationToken: cancellationToken),
                    (EntryPoint.File, true) => compiler.CompileFile<TemplateData>("Entry.pug", cancellationToken),
                    (EntryPoint.File, false) => compiler.CompileFile("Entry.pug", cancellationToken),
                    (EntryPoint.Reader, true) => compiler.Compile<TemplateData>(reader, cancellationToken: cancellationToken),
                    (EntryPoint.Reader, false) => compiler.Compile(reader, cancellationToken: cancellationToken),
                    (_, true) => compiler.CompileText<TemplateData>("p Text", cancellationToken: cancellationToken),
                    _ => compiler.CompileText("p Text", cancellationToken: cancellationToken)
                };
            })!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static async Task CompileText_GenericShouldCompile()
        {
            CompilationResult<TemplateData> result = new TemplateCompiler(TestCompilationOptions.Default).CompileText<TemplateData>("p= ElementName");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That(result.RenderDelegate, Is.Not.Null);
            Assert.That(await result.RenderDelegate!.RenderStringAsync(new RenderingOptions<TemplateData> { Model = new TemplateData() }).ConfigureAwait(false), Is.EqualTo("<p>aside</p>"));
        }

        [Test]
        public static async Task CompileText_RepeatedCompilationShouldUseCurrentSource([Values] bool named, [Values] bool reuseCompiler)
        {
            TemplateCompiler compiler = new(TestCompilationOptions.Default);
            SourceDocument? document = named ? new("Template.pug") : null;

            _ = compiler.CompileText("p First", document);

            AsyncRenderDelegate render = (reuseCompiler ? compiler : new TemplateCompiler(TestCompilationOptions.Default)).CompileText("p Second", document).RenderDelegate!;

            string actual = await render.RenderStringAsync(new RenderingOptions()).ConfigureAwait(false);

            Assert.That(actual, Is.EqualTo("<p>Second</p>"));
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

        // Emission succeeds before the configured loader throws, so the original loading exception
        // must reach the caller rather than being converted into template diagnostics.
        [Test]
        public static void CompileText_ShouldPropagateAssemblyLoadFailure()
        {
            FileLoadException expected = new("Image unavailable");
            Mock<IAssemblyLoader> loader = CreateLoaderMock();
            loader.Setup(instance => instance.Load(It.IsAny<Assembly>(), It.IsAny<Stream>())).Throws(expected);
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { AssemblyLoader = loader.Object });

            FileLoadException actual = Assert.Throws<FileLoadException>(() => compiler.CompileText("p Text"))!;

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
                    AsyncRenderDelegate render = new TemplateCompiler(TestCompilationOptions.Default).CompileFile(path).RenderDelegate!;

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
                    AsyncRenderDelegate<TemplateData> render = new TemplateCompiler(TestCompilationOptions.Default).CompileFile<TemplateData>(path).RenderDelegate!;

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

                    AsyncRenderDelegate<TemplateData>
                        first = compiler.CompileFile<TemplateData>(path).RenderDelegate!,
                        second = (reuseCompiler ? compiler : new TemplateCompiler(TestCompilationOptions.Default)).CompileFile<TemplateData>(path).RenderDelegate!;

                    Assert.That(second.Method.DeclaringType!.Assembly, Is.Not.SameAs(first.Method.DeclaringType!.Assembly));
                }
            );
        }
    }
}
