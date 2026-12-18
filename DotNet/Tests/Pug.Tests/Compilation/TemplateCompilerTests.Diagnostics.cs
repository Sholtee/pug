/********************************************************************************
* TemplateCompilerTests.Diagnostics.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    internal static partial class TemplateCompilerTests
    {
        // ElementName belongs to TemplateData and cannot bind against EmptyModel.
        // Reference resolution is allowed, but diagnostics must never load a compiled assembly.
        [Test]
        public static void GetDiagnostics_ShouldUseModelAwareBinding([Values] EntryPoint entryPoint, [Values] bool hasModel)
        {
            const string c_source = "p= ElementName";
            Mock<IAssemblyLoader> loader = CreateLoaderMock();
            TemplateCompiler compiler = new
            (
                CreateEntryOptions(c_source) with
                {
                    AssemblyLoader = loader.Object
                }
            );

            TemplateDiagnostics result = hasModel
                ? Query<TemplateData>(compiler, c_source, entryPoint)
                : Query<EmptyModel>(compiler, c_source, entryPoint);

            Assert.That(result.IsSuccess, Is.EqualTo(hasModel));
            if (!hasModel)
                Assert.That(result.Diagnostics, Has.Some.Property(nameof(Diagnostic.Code)).EqualTo("CS0103"));

            loader.Verify
            (
                instance => instance.Load
                (
                    It.IsAny<Assembly>(),
                    It.IsAny<Stream>()
                ),
                Times.Never
            );
        }

        // The source combines lexer and parser failures with an unresolved C# name missing.
        // Only the two front-end diagnostics should be returned; binding and assembly loading must not run.
        [Test]
        public static void TemplateChecking_ShouldStopBeforeBackendForFailedParse([Values] bool diagnosticsOnly)
        {
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            TemplateCompiler compiler = new
            (
                TestCompilationOptions.Default with
                {
                    AssemblyLoader = loader.Object
                }
            );
            const string c_source = "div#first#second\n?\np= Missing";

            TemplateDiagnostics result = diagnosticsOnly
                ? compiler.GetDiagnosticsText<EmptyModel>(c_source)
                : compiler.CompileText<EmptyModel>(c_source);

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

        [TestCase(": p Body\nelse: p Outside", 3)]
        [TestCase(": each (int item) in new int[0]: p= item\nelse if true: p Outside", 3)]
        [TestCase(": p\n  b Body\nelse: p Outside", 4)]
        [TestCase("\n  p Body\nelse if true: p Outside", 4)]
        public static void GetDiagnosticsFile_ShouldReportUnmatchedBranchAfterInheritedMixin(string body, int line)
        {
            Dictionary<string, string> sources = new()
            {
                [c_entryFile] = $"extends Layout\nmixin panel(){body}",
                ["Layout.pug"] = "main"
            };
            TemplateCompiler compiler = new
            (
                CreateOptions(sources, out _)
            );
            TemplateDiagnostics result = compiler.GetDiagnosticsFile<EmptyModel>(c_entryFile);
            Diagnostic error = result.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsSuccess, Is.False);
                    Assert.That(error.Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(error.Code, Is.EqualTo("PUG014"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(line, 1)));
                }
            );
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

            TemplateDiagnostics result = emit
                ? s_compiler.CompileText<EmptyModel>(c_source)
                : s_compiler.GetDiagnosticsText<EmptyModel>(c_source);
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
    }
}