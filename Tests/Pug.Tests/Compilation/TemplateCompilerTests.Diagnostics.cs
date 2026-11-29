/********************************************************************************
* TemplateCompilerTests.Diagnostics.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using Moq.Protected;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        #region Private
        private static Mock<IAssemblyLoader> CreateLoaderMock()
        {
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            loader
                .Setup(instance => instance.Resolve(It.IsAny<Assembly>(), It.IsAny<AssemblyName>()))
                .Returns((Assembly context, AssemblyName name) => TestCompilationOptions.Default.AssemblyLoader.Resolve(context, name));
            return loader;
        }

        private static TemplateDiagnostics Query
        (
            TemplateCompiler compiler,
            string source,
            EntryPoint entryPoint,
            bool hasModel,
            CancellationToken cancellationToken = default
        )
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using MemoryStream input = new(Encoding.UTF8.GetBytes(source));
            using StringReader reader = new(source);

            return (entryPoint, hasModel) switch
            {
                (EntryPoint.Stream, true) => compiler.GetDiagnostics<TemplateData>(input, document, cancellationToken),
                (EntryPoint.Stream, false) => compiler.GetDiagnostics<EmptyModel>(input, document, cancellationToken),
                (EntryPoint.File, true) => compiler.GetDiagnosticsFile<TemplateData>(document.FilePath!, cancellationToken),
                (EntryPoint.File, false) => compiler.GetDiagnosticsFile<EmptyModel>(document.FilePath!, cancellationToken),
                (EntryPoint.Reader, true) => compiler.GetDiagnostics<TemplateData>(reader, document, cancellationToken),
                (EntryPoint.Reader, false) => compiler.GetDiagnostics<EmptyModel>(reader, document, cancellationToken),
                (_, true) => compiler.GetDiagnosticsText<TemplateData>(source, document, cancellationToken),
                _ => compiler.GetDiagnosticsText<EmptyModel>(source, document, cancellationToken)
            };
        }
        #endregion

        [Test]
        public static void GetDiagnostics_ShouldRejectNullStream()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                s_compiler.GetDiagnostics<EmptyModel>((Stream) null!);
            });
        }

        // An unconfigured stream mock reports CanRead = false, exercising validation before any read.
        [Test]
        public static void GetDiagnostics_ShouldRejectUnreadableStream()
        {
            Mock<Stream> source = new();

            Assert.Throws<ArgumentException>(() =>
            {
                s_compiler.GetDiagnostics<EmptyModel>(source.Object);
            });
        }

        [TestCase(null, typeof(ArgumentNullException))]
        [TestCase("", typeof(ArgumentException))]
        public static void GetDiagnosticsFile_ShouldRejectInvalidPath(string? path, Type exceptionType)
        {
            Assert.Throws(exceptionType, () =>
            {
                s_compiler.GetDiagnosticsFile<EmptyModel>(path!);
            });
        }

        // Duplicate IDs cause a template error without a stream failure, so CanRead checks whether
        // the caller's stream remains open on the diagnostic-failure path.
        [Test]
        public static void GetDiagnostics_ShouldLeaveSourceOpenForInvalidTemplate()
        {
            using MemoryStream source = new(Encoding.UTF8.GetBytes("div#first#second"));

            TemplateDiagnostics result = s_compiler.GetDiagnostics<EmptyModel>(source);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(source.CanRead, Is.True);
            });
        }

        // ElementName belongs to TemplateData and cannot bind against EmptyModel.
        // Reference resolution is allowed, but diagnostics must never load a compiled assembly.
        [Test]
        public static void GetDiagnostics_ShouldUseModelAwareBinding([Values] EntryPoint entryPoint, [Values] bool hasModel)
        {
            const string c_source = "p= ElementName";
            Mock<IAssemblyLoader> loader = CreateLoaderMock();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Returns(() => new StringReader(c_source));
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { AssemblyLoader = loader.Object, SourceFactory = sourceFactory.Object });

            TemplateDiagnostics result = Query(compiler, c_source, entryPoint, hasModel);

            Assert.That(result.IsSuccess, Is.EqualTo(hasModel));
            if (!hasModel)
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0103"));
            loader.Verify(instance => instance.Load(It.IsAny<Assembly>(), It.IsAny<Stream>()), Times.Never);
        }

        // The shared template uses target-typed new, which requires C# 9; C# 8 must report CS8400.
        // The loader permits reference resolution while verifying that no compiled assembly is loaded.
        [Test]
        public static void GetDiagnostics_ShouldHonorLanguageVersion([Values] EntryPoint entryPoint)
        {
            Mock<IAssemblyLoader> loader = CreateLoaderMock();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Returns(() => new StringReader(c_statementTemplate));
            TemplateCompiler compiler = new(TestCompilationOptions.Default with
            {
                LanguageVersion = "8.0",
                AssemblyLoader = loader.Object,
                SourceFactory = sourceFactory.Object
            });

            TemplateDiagnostics result = Query(compiler, c_statementTemplate, entryPoint, false);

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS8400"));
            });
            loader.Verify(instance => instance.Load(It.IsAny<Assembly>(), It.IsAny<Stream>()), Times.Never);
        }

        // The source combines lexer and parser failures with an unresolved C# name missing.
        // Only the two front-end diagnostics should be returned; binding and assembly loading must not run.
        [Test]
        public static void TemplateChecking_ShouldStopBeforeBackendForFailedParse([Values] bool diagnosticsOnly)
        {
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { AssemblyLoader = loader.Object });
            const string c_source = "div#first#second\n?\np= Missing";

            TemplateDiagnostics result = diagnosticsOnly switch
            {
                true => compiler.GetDiagnosticsText<EmptyModel>(c_source),
                _ => compiler.CompileText<EmptyModel>(c_source)
            };

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.EntryDocument, Is.Null);
                Assert.That(result.ModelType, Is.EqualTo(typeof(EmptyModel)));
                Assert.That(result.Diagnostics, Has.Count.EqualTo(2));
                Assert.That(result.Diagnostics.Select(diagnostic => diagnostic.Origin), Is.EqualTo(new[] { DiagnosticOrigin.Lexer, DiagnosticOrigin.Parser }));
            });
            loader.VerifyNoOtherCalls();
        }

        [Test]
        public static void GetDiagnostics_ShouldPropagateCancellation([Values] EntryPoint entryPoint)
        {
            CancellationToken cancellationToken = new(canceled: true);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Returns(() => new StringReader("p Text"));
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => Query(compiler, "p Text", entryPoint, false, cancellationToken)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static void GetDiagnosticsText_ShouldRejectNullSource()
        {
            Assert.Throws<ArgumentNullException>(() =>
            {
                s_compiler.GetDiagnosticsText<EmptyModel>(null!);
            });
        }

        // File entry points acquire the reader through SourceFactory, making the compiler responsible
        // for disposing it after either a successful check or a duplicate-ID error.
        [Test]
        public static void TemplateChecking_ShouldDisposeOwnedFileReader([Values] bool invalidTemplate, [Values] bool diagnosticsOnly)
        {
            Mock<StringReader> reader = new(invalidTemplate ? "div#first#second" : "p Text") { CallBase = true };
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Returns(reader.Object);
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });

            TemplateDiagnostics result = diagnosticsOnly switch
            {
                true => compiler.GetDiagnosticsFile<EmptyModel>("Entry.pug"),
                _ => compiler.CompileFile<EmptyModel>("Entry.pug")
            };

            Assert.That(result.IsSuccess, Is.EqualTo(!invalidTemplate));
            reader.Protected().Verify("Dispose", Times.Once(), true, true);
        }

        [Test]
        public static void TemplateChecking_ShouldPropagateEntryFileFailure([Values] bool diagnosticsOnly)
        {
            IOException expected = new("Source unavailable");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(It.IsAny<SourceDocument>())).Throws(expected);
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });

            IOException actual = Assert.Throws<IOException>(() =>
            {
                if (diagnosticsOnly)
                    compiler.GetDiagnosticsFile<EmptyModel>("Entry.pug");
                else
                    compiler.CompileFile<EmptyModel>("Entry.pug");
            })!;

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public static void TemplateChecking_ShouldPropagateStreamReadFailure([Values] bool diagnosticsOnly)
        {
            IOException expected = new("Source unavailable");
            Mock<Stream> source = new() { CallBase = true };
            source.SetupGet(stream => stream.CanRead).Returns(true);
            source.Setup(stream => stream.Read(It.IsAny<byte[]>(), It.IsAny<int>(), It.IsAny<int>())).Throws(expected);

            IOException actual = Assert.Throws<IOException>(() =>
            {
                if (diagnosticsOnly)
                    s_compiler.GetDiagnostics<EmptyModel>(source.Object);
                else
                    s_compiler.Compile<EmptyModel>(source.Object);
            })!;

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public static void TemplateChecking_ShouldPropagateReferenceResolutionFailure([Values] bool diagnosticsOnly)
        {
            FileNotFoundException expected = new("Reference unavailable");
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            loader.Setup(instance => instance.Resolve(It.IsAny<Assembly>(), It.IsAny<AssemblyName>())).Throws(expected);
            TemplateCompiler compiler = new(TestCompilationOptions.Default with { AssemblyLoader = loader.Object });

            FileNotFoundException actual = Assert.Throws<FileNotFoundException>(() =>
            {
                if (diagnosticsOnly)
                    compiler.GetDiagnosticsText<TemplateData>("p Text");
                else
                    compiler.CompileText<TemplateData>("p Text");
            })!;

            Assert.That(actual, Is.SameAs(expected));
        }

        // Generated code disables warnings; restore CS0219 so the unused local produces a warning.
        // Successful compilation must retain that warning and still provide a usable renderer.
        [Test]
        public static async Task Compile_ShouldExposeRendererWhenWarningsAllowSuccess()
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>("-\n  #pragma warning restore CS0219\n  int unused = 1;\np Text");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0219"));
                Assert.That(result.Diagnostics, Has.None.Property(nameof(Diagnostic.Severity)).EqualTo(DiagnosticSeverity.Error));
            });

            Assert.That(await result.RenderDelegate!.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false), Is.EqualTo("<p>Text</p>"));
        }

        // InaccessibleModel is private to this fixture, so the generated assembly cannot access it.
        // Even literal markup requires an accessible model type and must report CS0122 here.
        [Test]
        public static void TemplateChecking_ShouldReportInaccessibleModel([Values] bool diagnosticsOnly)
        {
            TemplateDiagnostics result = diagnosticsOnly ? s_compiler.GetDiagnosticsText<InaccessibleModel>("p Text") : s_compiler.CompileText<InaccessibleModel>("p Text");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0122"));
            });
        }

        [Test]
        public static void TemplateChecking_ShouldRejectExplicitInternalAccessByDefault([Values] bool diagnosticsOnly)
        {
            CompilationOptions options = TestCompilationOptions.Default with { References = [typeof(TemplateData).Assembly] };
            TemplateCompiler compiler = new(options);

            TemplateDiagnostics result = diagnosticsOnly ? compiler.GetDiagnosticsText<EmptyModel>(c_explicitInternalMember) : compiler.CompileText<EmptyModel>(c_explicitInternalMember);

            Assert.That(result.IsSuccess, Is.False);
        }

        [Test]
        public static void GetDiagnostics_ShouldAcceptExplicitPrivateAccessWhenEnabled()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);

            TemplateDiagnostics result = compiler.GetDiagnosticsText<InaccessibleModel>(c_explicitPrivateAccess);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
        }

        [Test]
        public static void GetDiagnostics_ShouldExcludePrivatePropertiesFromBareModelVariables()
        {
            CompilationOptions options = TestCompilationOptions.Default with { IgnoreAccessibility = true };
            TemplateCompiler compiler = new(options);

            TemplateDiagnostics result = compiler.GetDiagnosticsText<InaccessibleModel>("p= PrivateCaption");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0103"));
            });
        }

        // Missing is not defined on TemplateData, so CS0103 must accompany a failed result with no typed renderer.
        [Test]
        public static void Compile_ShouldRemoveTypedRendererOnBindingFailure()
        {
            CompilationResult<TemplateData> result = s_compiler.CompileText<TemplateData>("p= Missing");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                Assert.That(result.RenderDelegate, Is.Null);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0103"));
            });
        }

        // Generated code disables warnings; restore CS0219 to make the unused local observable
        // and verify that a successful diagnostics result still includes the warning.
        [Test]
        public static void GetDiagnostics_ShouldKeepWarningsOnSuccess()
        {
            TemplateDiagnostics result = s_compiler.GetDiagnosticsText<EmptyModel>("-\n  #pragma warning restore CS0219\n  int unused = 1;\np Text");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.True);
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0219"));
            });
        }

        // Pug creates a new SourceDocument from the filename Roslyn reports through the #line mapping.
        // The logical name must survive that round trip verbatim, including percent sequences, quotes, and line breaks.
        [TestCase("Views/100%20ready.pug")]
        [TestCase("Views/\"Page\"\r\n\u2028.pug")]
        public static void GetDiagnosticsText_ShouldPreserveLogicalDocumentName(string name)
        {
            SourceDocument document = new(name);
            TemplateDiagnostics result = s_compiler.GetDiagnosticsText<EmptyModel>("p= Missing", document);
            Diagnostic error = result.Diagnostics.Single(static diagnostic => diagnostic.Code == "CS0103");

            Assert.That(error.Document?.Name, Is.EqualTo(document.Name));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void TemplateChecking_ShouldReportEachDirectiveWarningOnce(bool emit)
        {
            const string c_source = "-\n  #pragma warning restore CS1030\n  #warning repeat\n  ;\n  #warning repeat";
            TemplateDiagnostics result = emit ? s_compiler.CompileText<EmptyModel>(c_source) : s_compiler.GetDiagnosticsText<EmptyModel>(c_source);
            Diagnostic[] warnings = [.. result.Diagnostics.Where(static diagnostic => diagnostic.Code == "CS1030")];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsSuccess, Is.True);
                    Assert.That(warnings, Has.Length.EqualTo(2));
                    Assert.That(warnings.Select(static diagnostic => diagnostic.Message), Is.EqualTo(new[] { "#warning: 'repeat'", "#warning: 'repeat'" }));
                    Assert.That(warnings.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(DiagnosticSeverity.Warning));
                    Assert.That(warnings.Select(static diagnostic => diagnostic.Origin), Is.All.EqualTo(DiagnosticOrigin.Compilation));
                }
            );
        }

        // The final pragma belongs to wrapper trivia during parsing but must affect the following warning directive.
        [TestCase(false)]
        [TestCase(true)]
        public static void TemplateChecking_ShouldHonorTrailingWarningSuppression(bool emit)
        {
            const string c_source = "-\n  #pragma warning restore CS1030\n  ;\n  #pragma warning disable CS1030\n  #warning hidden\np Text";
            TemplateDiagnostics result = emit ? s_compiler.CompileText<EmptyModel>(c_source) : s_compiler.GetDiagnosticsText<EmptyModel>(c_source);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsSuccess, Is.True);
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Code), Does.Not.Contain("CS1030"));
                }
            );
        }
    }
}