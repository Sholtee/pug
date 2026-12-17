/********************************************************************************
* TemplateCompilerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        private const string c_accessAttributeName = "System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute";

        private const string c_explicitInternalMember = "p= global::Pug.Compilation.Tests.TemplateData.InternalTitle";

        private const string c_explicitPrivateAccess =
            "p= Caption + global::Pug.Compilation.Tests.TemplateCompilerTests.InaccessibleModel.GetPrivateCaption()";

        // Default-option scenarios share metadata while referenced sources remain unchanged.
        private static readonly TemplateCompiler s_compiler = new(TestCompilationOptions.Default);

        private sealed class InaccessibleModel
        {
            private static string GetPrivateCaption() => new InaccessibleModel().PrivateCaption;

            private string PrivateCaption { get; } = " secret";

            public string Caption { get; } = "Public";
        }

        private class CaptionModel
        {
            public string Caption { get; } = "Public";
        }

        private sealed class ModelWithHiddenCaption : CaptionModel
        {
            private new int Caption { get; } = 42;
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
            using MemoryStream source = new(Encoding.UTF8.GetBytes("p Stream"));

            AsyncRenderDelegate<EmptyModel> render = s_compiler.Compile<EmptyModel>(source).RenderDelegate!;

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
        public static async Task Compile_ShouldRenderWithModel()
        {
            CompilationResult<TemplateData> result = s_compiler.CompileText<TemplateData>("p= ElementName");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That(await result.RenderDelegate!.RenderStringAsync(new TemplateData(), new RenderOptions()).ConfigureAwait(false), Is.EqualTo("<p>aside</p>"));
        }

        // The names deliberately reference missing variables; quoting keeps them literal.
        [TestCase("div(\"{...attributes}\"=\"literal\")", "<div {...attributes}=\"literal\"></div>")]
        [TestCase("div('!{...attributes}'=\"literal\")", "<div !{...attributes}=\"literal\"></div>")]
        [TestCase("div(\"{...attributes}\")", "<div {...attributes}=\"{...attributes}\"></div>")]
        [TestCase("p #[span('!{...attributes}')]", "<p><span !{...attributes}=\"!{...attributes}\"></span></p>")]
        public static async Task Compile_ShouldRenderQuotedSpreadShapedAttributeName(string source, string expected)
        {
            CompilationResult<TemplateData> result = s_compiler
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
        public static async Task Compile_ShouldPreserveDoubledBracesInOrdinaryAttributeName()
        {
            CompilationResult<TemplateData> result = s_compiler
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
        public static async Task Compile_ShouldRenderWithValueTypeModel()
        {
            AsyncRenderDelegate<int> render = s_compiler
                .CompileText<int>("p Value")
                .RenderDelegate!;

            string html = await render.RenderStringAsync(0, new RenderOptions()).ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<p>Value</p>"));
        }

        // KeyValuePair has no == operator, so model == null would fail to compile.
        // Casting the model to object for the null check allows this struct to
        // compile and render.
        [Test]
        public static async Task Compile_ShouldRenderWithStructModelWithoutEqualityOperator()
        {
            AsyncRenderDelegate<KeyValuePair<string, int>> render = s_compiler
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
                await result.RenderDelegate!.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false),
                Is.EqualTo("<p>TemplateData</p>")
            );
        }

        [Test]
        public static async Task Compile_ShouldRenderExplicitPrivateAccessWhenEnabled()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);
            CompilationResult<InaccessibleModel> result = compiler.CompileText<InaccessibleModel>(c_explicitPrivateAccess);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!.RenderStringAsync(new InaccessibleModel(), RenderOptions.Default).ConfigureAwait(false),
                Is.EqualTo("<p>Public secret</p>")
            );
        }

        [Test]
        public static void Compile_ShouldDefineInternalAccessAttributeInGeneratedAssembly()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);
            CompilationResult<InaccessibleModel> result = compiler.CompileText<InaccessibleModel>(c_explicitPrivateAccess);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            Assembly generated = result.RenderDelegate!.Method.DeclaringType!.Assembly;
            Type attributeType = generated.GetType(c_accessAttributeName, throwOnError: true)!;
            PropertyInfo assemblyName = attributeType.GetProperty("AssemblyName")!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(attributeType.IsNotPublic, Is.True);
                    Assert.That(attributeType.Assembly, Is.SameAs(generated));
                    Assert.That(typeof(TemplateCompiler).Assembly.GetType(c_accessAttributeName), Is.Null);
                    Assert.That
                    (
                        generated.GetCustomAttributes(attributeType, inherit: false).Select(grant => assemblyName.GetValue(grant)),
                        Does.Contain(typeof(InaccessibleModel).Assembly.GetName().Name)
                    );
                }
            );
        }

        [Test]
        public static void Compile_ShouldOmitAccessAttributesByDefault()
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>("p Text");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            Assembly generated = result.RenderDelegate!.Method.DeclaringType!.Assembly;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generated.GetType(c_accessAttributeName), Is.Null);
                    Assert.That
                    (
                        generated.CustomAttributes.Select(attribute => attribute.AttributeType.FullName),
                        Does.Not.Contain(c_accessAttributeName)
                    );
                }
            );
        }

        [TestCase("Title", "<p>base title</p>")]
        [TestCase("Subtitle", "<p>base subtitle</p>")]
        [TestCase("Caption", "<p>derived caption</p>")]
        public static async Task Compile_ShouldReadSelectedModelProperty(string name, string expected)
        {
            CompilationResult<DerivedPropertyModel> result = s_compiler.CompileText<DerivedPropertyModel>($"p= {name}");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!.RenderStringAsync(new DerivedPropertyModel(), RenderOptions.Default).ConfigureAwait(false),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static async Task Compile_ShouldReadInheritedPublicPropertyHiddenByPrivateProperty()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);
            CompilationResult<ModelWithHiddenCaption> result = compiler.CompileText<ModelWithHiddenCaption>("p= Caption");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!.RenderStringAsync(new ModelWithHiddenCaption(), RenderOptions.Default).ConfigureAwait(false),
                Is.EqualTo("<p>Public</p>")
            );
        }

        [Test]
        public static async Task Compile_ShouldRenderNonPublicMemberFromExplicitReference()
        {
            CompilationOptions options = TestCompilationOptions.Default with
            {
                IgnoreAccessibility = true,
                References = [typeof(TemplateData).Assembly]
            };
            TemplateCompiler compiler = new(options);
            CompilationResult<EmptyModel> result = compiler.CompileText<EmptyModel>(c_explicitInternalMember);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That
            (
                await result.RenderDelegate!.RenderStringAsync(EmptyModel.Instance, RenderOptions.Default).ConfigureAwait(false),
                Is.EqualTo("<p>Internal</p>")
            );
        }

        [Test]
        public static async Task Compile_RepeatedCompilationShouldUseCurrentSource([Values] bool named)
        {
            TemplateCompiler compiler = new(TestCompilationOptions.Default);
            SourceDocument? document = named ? new("Template.pug") : null;

            Assert.That(compiler.CompileText<EmptyModel>("p First", document).IsSuccess, Is.True);

            AsyncRenderDelegate<EmptyModel> render = compiler.CompileText<EmptyModel>("p Second", document).RenderDelegate!;

            string actual = await render.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false);

            Assert.That(actual, Is.EqualTo("<p>Second</p>"));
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
                .Returns((Assembly context, Stream image) => TestCompilationOptions.Default.AssemblyLoader.Load(context, image));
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
        public static void Compile_ShouldPropagateAssemblyLoadFailure()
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
                    AsyncRenderDelegate<EmptyModel> render = s_compiler.CompileFile<EmptyModel>(path).RenderDelegate!;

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
