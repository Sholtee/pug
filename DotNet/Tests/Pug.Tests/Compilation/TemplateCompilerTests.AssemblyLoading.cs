/********************************************************************************
* TemplateCompilerTests.AssemblyLoading.cs                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        [Test]
        public static async Task Compile_ShouldUseExplicitAssemblyReferences()
        {
            const string c_source = "p= typeof(Pug.Compilation.Tests.TemplateData).Name";
            CompilationResult<EmptyModel> missingReference = s_compiler.CompileText<EmptyModel>(c_source);

            Assert.That(missingReference.IsSuccess, Is.False);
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
            Assert.That
            (
                await result.RenderDelegate!
                    .RenderStringAsync
                    (
                        EmptyModel.Instance,
                        new RenderOptions()
                    )
                    .ConfigureAwait(false),
                Is.EqualTo("<p>TemplateData</p>")
            );
        }

        [Test]
        public static void Compile_CustomAssemblyLoaderShouldReceiveModelAssemblyAndCompleteImage()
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
                instance => instance.Load
                (
                    It.IsAny<Assembly>(),
                    It.IsAny<Stream>()
                ),
                Times.Once
            );
        }

        [Test]
        public static void GetDiagnostics_CustomAssemblyLoaderShouldResolveTransitiveDependenciesUsingTheirReferencingAssemblies()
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
                instance => instance.Resolve
                (
                    typeof(TemplateData).Assembly,
                    It.Is<AssemblyName>(name => name.Name == "Moq")
                ),
                Times.Once
            );
            loader.Verify
            (
                instance => instance.Resolve
                (
                    typeof(Mock).Assembly,
                    It.Is<AssemblyName>(name => name.Name == "Castle.Core")
                ),
                Times.Once
            );
        }

        [Test]
        public static void TemplateChecking_ShouldPropagateReferenceResolutionFailure([Values] bool diagnosticsOnly)
        {
            FileNotFoundException expected = new("Reference unavailable");
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            loader
                .Setup
                (
                    instance => instance.Resolve
                    (
                        It.IsAny<Assembly>(),
                        It.IsAny<AssemblyName>()
                    )
                )
                .Throws(expected);
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    AssemblyLoader = loader.Object
                }
            );

            FileNotFoundException actual = Assert.Throws<FileNotFoundException>(() =>
            {
                if (diagnosticsOnly)
                    compiler.GetDiagnosticsText<TemplateData>("p Text");
                else
                    compiler.CompileText<TemplateData>("p Text");
            })!;

            Assert.That(actual, Is.SameAs(expected));
        }

        // Emission succeeds before the configured loader throws, so the original loading exception
        // must reach the caller rather than being converted into template diagnostics.
        [Test]
        public static void Compile_ShouldPropagateAssemblyLoadFailure()
        {
            FileLoadException expected = new("Image unavailable");
            Mock<IAssemblyLoader> loader = CreateLoaderMock();
            loader
                .Setup
                (
                    instance => instance.Load
                    (
                        It.IsAny<Assembly>(),
                        It.IsAny<Stream>()
                    )
                )
                .Throws(expected);
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    AssemblyLoader = loader.Object
                }
            );

            FileLoadException actual = Assert.Throws<FileLoadException>
            (
                () => compiler.CompileText<EmptyModel>("p Text")
            )!;

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public static void CompileFile_RepeatedCompilationShouldLoadDistinctAssemblies()
        {
            TemplateCompiler compiler = new
            (
                CreateEntryOptions("p File")
            );
            AsyncRenderDelegate<TemplateData>
                first = compiler.CompileFile<TemplateData>(c_entryFile).RenderDelegate!,
                second = compiler.CompileFile<TemplateData>(c_entryFile).RenderDelegate!;

            Assert.That(second.Method.DeclaringType!.Assembly, Is.Not.SameAs(first.Method.DeclaringType!.Assembly));
        }
    }
}
