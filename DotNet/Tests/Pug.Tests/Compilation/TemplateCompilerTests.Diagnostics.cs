/********************************************************************************
* TemplateCompilerTests.Diagnostics.cs                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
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

        // ReadOnlyMemory<char>.Span fails lowering before C# can report the missing name.
        [Test]
        public static void TemplateChecking_ShouldStopBeforeBackendForFailedLowering([Values] bool diagnosticsOnly)
        {
            const string c_source = "p= Missing";
            TemplateDiagnostics result = diagnosticsOnly
                ? s_compiler.GetDiagnosticsText<ReadOnlyMemory<char>>(c_source)
                : s_compiler.CompileText<ReadOnlyMemory<char>>(c_source);

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Diagnostics.Single().Origin, Is.EqualTo(DiagnosticOrigin.Lowering));
        }

        [TestCase("123 Hello", 1, "PUG028", DiagnosticOrigin.Lexer)]
        [TestCase("svg:1path", 1, "PUG028", DiagnosticOrigin.Lexer)]
        [TestCase("p #[123 Hello]", 5, "PUG028", DiagnosticOrigin.Lexer)]
        [TestCase("p(\"data key\"=\"x\") Hello", 3, "PUG029", DiagnosticOrigin.Parser)]
        [TestCase("p #[b(a/b)]", 7, "PUG029", DiagnosticOrigin.Parser)]
        public static void CompileText_ShouldRejectInvalidStaticName(string source, int column, string code, DiagnosticOrigin origin)
        {
            SourceDocument document = new("Test.pug");
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>(source, document);
            Diagnostic error = result.Diagnostics.Single();

            Assert.That(result.RenderDelegate, Is.Null);
            Assert.That(error.Code, Is.EqualTo(code));
            Assert.That(error.Origin, Is.EqualTo(origin));
            Assert.That(error.Document, Is.EqualTo(document));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, column)));
        }

        [Test]
        public static void GetDiagnosticsText_ShouldLocateEachInvalidAttributeName()
        {
            TemplateDiagnostics result = s_compiler.GetDiagnosticsText<EmptyModel>("p(\n  'data key'\n  a/b\n)");

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Diagnostics, Has.Count.EqualTo(2));
            Assert.That(result.Diagnostics.Select(error => error.Code), Is.All.EqualTo("PUG029"));
            Assert.That(result.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(2, 3)));
            Assert.That(result.Diagnostics[1].Location, Is.EqualTo(new SourceLocation(3, 3)));
        }

        [TestCase("while true\n  div\n    - break\np After")]
        [TestCase("div\n  - goto Done\n- Done: ;\np After")]
        [TestCase("case 1\n  when 1\n    div\n      - goto case 2\n  when 2: p Second")]
        [TestCase("case 1\n  when 1\n    div\n      - goto default\n  default: p Other")]
        public static void CompileText_ShouldRejectJumpsIntoTheTemplate(string source)
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>(source);

            Assert.That(result.RenderDelegate, Is.Null);
            Assert.That(result.Diagnostics.Single().Code, Is.EqualTo("PUG024"));
        }

        [Test]
        public static async Task CompileText_ShouldRenderSiblingsAfterBreakFromCSharpLoop()
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>("div\n  - while (true) { break; }\np After");

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            string html = await result.RenderDelegate!
                .RenderStringAsync(EmptyModel.Instance, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo("<div></div><p>After</p>"));
        }

        // Each append contributes six tokens per target and doubles the targets for the next one.
        // At the default limit the first ten fit (6,138 tokens), but the eleventh would reach 12,282.
        [TestCase(0, 2)]
        [TestCase(6, 5)]
        [TestCase(CodeGenerationOptions.DefaultMaxInheritanceExpansionTokens, 32)]
        public static void GetDiagnosticsFile_ShouldStopRepeatedNestedAppendsAtTheConfiguredLimit(int limit, int line)
        {
            Dictionary<string, string> sources = new()
            {
                [c_entryFile] = "extends Layout\n" + string.Concat
                (
                    Enumerable.Repeat("append content\n  section\n    append content\n", 13)
                ),
                ["Layout.pug"] = "block content"
            };
            TemplateCompiler compiler = new
            (
                CreateOptions(sources, out _) with
                {
                    CodeGeneration = CodeGenerationOptions.Default with
                    {
                        MaxInheritanceExpansionTokens = limit
                    }
                }
            );

            TemplateDiagnostics result = compiler.GetDiagnosticsFile<EmptyModel>(c_entryFile);
            Diagnostic error = result.Diagnostics.Single();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(error.Code, Is.EqualTo("PUG027"));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(line, 1)));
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

        [TestCase("- int unused = 123;\np Hello", "CS0219")]
        [TestCase("p= `\n  #warning output`\n  \"Hello\"", "CS1030")]
        [TestCase("- [System.Obsolete(\"Old\")] string Legacy() => \"Hello\";\np= Legacy()", "CS0618")]
#if NETCOREAPP
        [TestCase("each (System.TimeZone zone) in new object[0]\n  p= zone\nelse\n  p Hello", "CS0618")]
#endif
        public static async Task Compile_ShouldExposeRendererWhenWarningsAllowSuccess(string template, string code)
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>(template);

            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));
            Assert.That(result.Diagnostics.Single().Code, Is.EqualTo(code));
            Assert.That(await result.RenderDelegate!.RenderStringAsync(EmptyModel.Instance, new RenderOptions()).ConfigureAwait(false), Is.EqualTo("<p>Hello</p>"));
        }

        [TestCase("- int unused = 123;\np Hello", "CS0219", 1, 7)]
        [TestCase("-\n  #nullable enable\n  string? text = null;\np= text.Length", "CS8602", 4, 4)]
        [TestCase("-\n  #nullable disable\n  int x = 1;\np= x == x", "CS1718", 4, 4)]
        [TestCase("= `\n  #warning output`\n  1", "CS1030", 2, 12)]
        [TestCase("if `\n  #warning condition`\n  true\n  p Hello", "CS1030", 2, 12)]
        [TestCase("mixin m(int value)\n  p= value\n+m(`\n  #warning argument`\n  1)", "CS1030", 4, 12)]
        [TestCase("mixin m(`\n  #warning parameter`\n  int value)\n  p= value\n+m(1)", "CS1030", 2, 12)]
        [TestCase("p #{   #warning inline`\n  1}", "CS1030", 1, 17)]
        [TestCase("each (System.ExecutionEngineException ex) in new object[0]\n  p= ex", "CS0618", 1, 7)]
        [TestCase("div\n  for (object value,   System.ExecutionEngineException key) in new object[0]\n    p= key", "CS0618", 2, 24)]
        public static void GetDiagnostics_ShouldMapWarningsOnSuccess(string template, string code, int line, int column)
        {
            SourceDocument document = new("Page.pug");
            TemplateDiagnostics result = s_compiler.GetDiagnosticsText<EmptyModel>(template, document);
            Diagnostic warning = result.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsSuccess, Is.True);
                    Assert.That(warning.Code, Is.EqualTo(code));
                    Assert.That(warning.Severity, Is.EqualTo(DiagnosticSeverity.Warning));
                    Assert.That(warning.Origin, Is.EqualTo(DiagnosticOrigin.Compilation));
                    Assert.That(warning.Document?.Name, Is.EqualTo(document.Name));
                    Assert.That(warning.Location, Is.EqualTo(new SourceLocation(line, column)));
                }
            );
        }

        // A dynamically bound loop variable would defer the missing member error until rendering.
        [TestCase("int item", "item")]
        [TestCase("string value, int index", "index")]
        public static void GetDiagnostics_ShouldCheckDeclaredLoopTypesOnDynamicCollections(string declarations, string variable)
        {
            TemplateDiagnostics result = s_compiler.GetDiagnosticsText<JsonModel>($"each ({declarations}) in JsonData.items\n  p= {variable}.Missing");

            Assert.That(result.Diagnostics.Single().Code, Is.EqualTo("CS1061"));
        }

        [Test]
        public static void GetDiagnostics_ShouldEnableOnlyNullableAnnotationsByDefault()
        {
            TemplateDiagnostics result = s_compiler.GetDiagnosticsText<EmptyModel>("- string? text = null;\np= text.Length");

            Assert.That(result.Diagnostics, Is.Empty);
        }

        // The pragma covers both locals. The throw makes the generated write unreachable.
        [Test]
        public static void TemplateChecking_ShouldRespectWarningBoundaries([Values] bool emit)
        {
            const string c_source = "-\n  #pragma warning disable CS0219\n  int first = 1;\n  int second = 2;\n  throw new System.InvalidOperationException();\np Unreachable";

            TemplateDiagnostics result = emit
                ? s_compiler.CompileText<EmptyModel>(c_source)
                : s_compiler.GetDiagnosticsText<EmptyModel>(c_source);

            Assert.That(result.Diagnostics, Is.Empty);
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
            const string c_source = "-\n  #warning repeat\n  ;\n  #warning repeat";
            SourceDocument document = new("Page.pug");

            TemplateDiagnostics result = emit
                ? s_compiler.CompileText<EmptyModel>(c_source, document)
                : s_compiler.GetDiagnosticsText<EmptyModel>(c_source, document);
            Diagnostic[] warnings = [.. result.Diagnostics.Where(static diagnostic => diagnostic.Code == "CS1030")];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsSuccess, Is.True);
                    Assert.That(warnings, Has.Length.EqualTo(2));
                    Assert.That(warnings.Select(static warning => warning.Document?.Name), Is.All.EqualTo(document.Name));
                    Assert.That(warnings[0].Location, Is.EqualTo(new SourceLocation(2, 12)));
                    Assert.That(warnings[1].Location, Is.EqualTo(new SourceLocation(4, 12)));
                    Assert.That(warnings.Select(static diagnostic => diagnostic.Message), Is.EqualTo(new[] { "#warning: 'repeat'", "#warning: 'repeat'" }));
                    Assert.That(warnings.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(DiagnosticSeverity.Warning));
                    Assert.That(warnings.Select(static diagnostic => diagnostic.Origin), Is.All.EqualTo(DiagnosticOrigin.Compilation));
                }
            );
        }
    }
}