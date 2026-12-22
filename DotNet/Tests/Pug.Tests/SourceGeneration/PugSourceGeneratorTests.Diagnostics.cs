/********************************************************************************
* PugSourceGeneratorTests.Diagnostics.cs                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration.Tests
{
    using Properties;

    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        /// <summary>
        /// Represents both entries from <c>Expected.errors.json</c> and mapped Roslyn diagnostics
        /// so NUnit can compare them by value.
        /// </summary>
        /// <remarks>
        /// <c>Phase</c> records whether the generator or the compiler reported the error.
        /// Both can report C# diagnostics such as <c>CS1733</c>.
        /// </remarks>
        private sealed record ExpectedDiagnostic(string Phase, string Id, string File, int Line, int Column);

        private static IOrderedEnumerable<ExpectedDiagnostic> Order(IEnumerable<ExpectedDiagnostic> diagnostics) => diagnostics
            .OrderBy(static diagnostic => diagnostic.Phase, StringComparer.Ordinal)
            .ThenBy(static diagnostic => diagnostic.Id, StringComparer.Ordinal)
            .ThenBy(static diagnostic => diagnostic.File, StringComparer.Ordinal)
            .ThenBy(static diagnostic => diagnostic.Line)
            .ThenBy(static diagnostic => diagnostic.Column);

        private static string RelativePath(string path) => Path.GetFullPath(path)
            .Substring(s_projectDirectory.Length + 1)
            .Replace(Path.DirectorySeparatorChar, '/');

        private static ExpectedDiagnostic Snapshot(RoslynDiagnostic diagnostic, string phase)
        {
            FileLinePositionSpan span = diagnostic.Location.GetMappedLineSpan();

            return new ExpectedDiagnostic
            (
                phase,
                diagnostic.Id,
                RelativePath(span.Path),
                span.StartLinePosition.Line + 1,
                span.StartLinePosition.Character + 1
            );
        }
        #endregion

        public static IEnumerable<TestCaseData> InvalidCases
        {
            get
            {
                string fixtureDirectory = Path.Combine(s_projectDirectory, "SourceGeneration", "PugFiles", "Invalid");
                IEnumerable<string> expectedFiles = Directory
                    .EnumerateFiles(fixtureDirectory, "Expected.errors.json", SearchOption.AllDirectories)
                    .OrderBy(static path => path, StringComparer.Ordinal);

                foreach (string expectedFile in expectedFiles)
                {
                    string caseName = Path.GetDirectoryName(expectedFile)!
                        .Substring(fixtureDirectory.Length + 1)
                        .Replace(Path.DirectorySeparatorChar, '/');

                    yield return new TestCaseData(expectedFile).SetName
                    (
                        $"{nameof(PugSourceGenerator_ShouldReportExpectedErrorsForInvalidFile)}({caseName})"
                    );
                }
            }
        }

        [Test]
        public static void PugSourceGenerator_ShouldReportEachInvalidSettingOnceAcrossExports()
        {
            GeneratorDriverRunResult result = CreateDriver
            (
                new PugSourceGenerator(),
                options: CreateAnalyzerConfigOptions("relative/path", "invalid-", "-1")
            )
            .RunGenerators
            (
                CreateCompilation(c_entryAndOtherDeclarations)
            )
            .GetRunResult();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Diagnostics, Has.Length.EqualTo(3));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Id), Is.All.EqualTo("PUG903"));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.GetMessage(Resources.Culture)), Is.Unique);
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location), Is.All.EqualTo(Location.None));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_DuplicateExportShouldReportDiagnosticAndKeepFirstExport()
        {
            const string c_source = """
                [assembly: Pug.PugTemplate("First.pug", "Page")]
                [assembly: Pug.PugTemplate("Second.pug", "Page")]
                """;

            GeneratorRunResult result = CreatePugDriver
            (
                Template("First.pug", "p First"),
                Template("Second.pug", "p Second")
            )
            .RunGenerators
            (
                CreateCompilation(c_source)
            )
            .GetRunResult()
            .Results
            .Single();

            Assert.Multiple
            (
                () =>
                {
                    AssertDiagnostic(result.Diagnostics.Single(), "PUG904", string.Format(Resources.Culture, Resources.SourceGenerator_DuplicateExport, "Page"));
                    Assert.That(result.GeneratedSources.Count(static source => source.HintName.StartsWith("Pug.Templates.Export.", StringComparison.Ordinal)), Is.EqualTo(1));
                    Assert.That(result.GeneratedSources.Count(static source => source.HintName.StartsWith("Template_", StringComparison.Ordinal)), Is.EqualTo(1));
                    Assert.That
                    (
                        result.GeneratedSources.Single(static source => source.HintName.StartsWith("Template_", StringComparison.Ordinal)).SourceText.ToString(),
                        Does.Contain("First").And.Not.Contain("Second")
                    );
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_FailedSharedImplementationShouldNotEmitAliasCatalog()
        {
            const string c_source = """
                [assembly: Pug.PugTemplate("Entry.pug", "Page")]
                [assembly: Pug.PugTemplate("Entry.pug", "Alias")]
                """;

            GeneratorDriver driver = CreatePugDriver
            (
                Template("Entry.pug", "if true")
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_source),
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(2));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Id), Is.All.EqualTo("PUG001"));
                    Assert.That(GeneratedSources(driver), Is.Empty);
                    Assert.That(augmented.GetDiagnostics().Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error), Is.Empty);
                }
            );
        }

        [TestCase("- int unused = 123;\np Hello", "CS0219", 1, 7)]
        [TestCase("- [System.Obsolete(\"Old\")] string Legacy() => \"Hello\";\np= Legacy()", "CS0618", 2, 4)]
        [TestCase("- string title = null;\np= title", "CS8600", 1, 18)]
        [TestCase("- string? text = null;\np= text.Length", "CS8602", 2, 4)]
        [TestCase("- string? text = null;\n:arguments(label=text.Length)", "CS8602", 2, 18)]
        [TestCase("-\n  #nullable disable\n  int x = 1;\np= x == x", "CS1718", 4, 4)]
        [TestCase("-\n  #pragma warning disable CS0219\n  int a = 1;\n  int b = 2;\n  #pragma warning restore CS0219\n  int c = 3;", "CS0219", 6, 7)]
        [TestCase("-\n  ;\n  #warning repeat", "CS1030", 3, 12)]
        [TestCase("= `\n  #warning output`\n  1", "CS1030", 2, 12)]
        [TestCase("if `\n  #warning condition`\n  true\n  p Hello", "CS1030", 2, 12)]
        [TestCase("mixin m(int value)\n  p= value\n+m(`\n  #warning argument`\n  1)", "CS1030", 4, 12)]
        [TestCase("mixin m(`\n  #warning parameter`\n  int value)\n  p= value\n+m(1)", "CS1030", 2, 12)]
        [TestCase("p #{   #warning inline`\n  1}", "CS1030", 1, 17)]
        [TestCase("each (System.ExecutionEngineException ex) in new object[0]\n  p= ex", "CS0618", 1, 7)]
        [TestCase("div\n  for (object value,   System.ExecutionEngineException key) in new object[0]\n    p= key", "CS0618", 2, 24)]
        [TestCase("each (System.Collections.Generic.List<   System.ExecutionEngineException> items, int i) in new object[0]\n  p= items", "CS0618", 1, 42)]
        public static void PugSourceGenerator_ShouldExposeOnlyMappedTemplateWarnings(string template, string code, int line, int column)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);

            CreatePugDriver
            (
                Template("Entry.pug", template)
            )
            .RunGeneratorsAndUpdateCompilation
            (
                compilation.WithOptions
                (
                    compilation.Options.WithNullableContextOptions(NullableContextOptions.Enable)
                ),
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            RoslynDiagnostic warning = augmented.GetDiagnostics().Single();

            Assert.That(diagnostics, Is.Empty);
            Assert.That(warning.Severity, Is.EqualTo(RoslynDiagnosticSeverity.Warning));
            Assert.That
            (
                Snapshot(warning, "Compiler"),
                Is.EqualTo(new ExpectedDiagnostic("Compiler", code, "SourceGeneration/Virtual/Entry.pug", line, column))
            );
        }

        [TestCase("- int unused = 123;", 0, NullableContextOptions.Disable)]
        [TestCase("- string? text = null;\np= text.Length", 4, NullableContextOptions.Annotations)]
        [TestCase("- string title = null;\np= title", 4, NullableContextOptions.Warnings)]
        [TestCase(":arguments(label=null)", 4, NullableContextOptions.Enable)]
        [TestCase("- string? text = null;\n:plain\n  #{text}", 4, NullableContextOptions.Enable)]
        public static void PugSourceGenerator_ShouldRespectConsumerWarningSettings(string template, int warningLevel, NullableContextOptions nullableContext)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);

            CreatePugDriver
            (
                Template("Entry.pug", template)
            )
            .RunGeneratorsAndUpdateCompilation
            (
                compilation.WithOptions
                (
                    compilation.Options
                        .WithWarningLevel(warningLevel)
                        .WithNullableContextOptions(nullableContext)
                ),
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            Assert.That(diagnostics, Is.Empty);
            Assert.That(augmented.GetDiagnostics(), Is.Empty);
        }

        [Test]
        public static void PugSourceGenerator_ShouldLocateJumpKeywordsAfterUnicodeLineSeparator()
        {
            CreatePugDriver
            (
                Template("Entry.pug", "- if (true)\u0085break; continue")
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_entryDeclaration),
                out _,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Id), Is.All.EqualTo("PUG024"));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location.SourceSpan.Start), Is.EqualTo(new[] { 12, 19 }));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_ShouldReportParserErrorsAfterCompositionDiagnostics()
        {
            GeneratorDriver driver = CreatePugDriver
            (
                Template("Entry.pug", "div#first#second\nif\n  p Body\np Valid\nelse")
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_entryDeclaration),
                out _,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(3));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Id), Is.EqualTo(new[] { "CS1733", "PUG014", "PUG014" }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location.GetLineSpan().Path), Is.All.EqualTo(VirtualPath("Entry.pug")));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line), Is.EqualTo(new[] { 1, 0, 4 }));
                    Assert.That(GeneratedSources(driver), Is.Empty);
                }
            );
        }

        // Diagnostic discovery order spans both source documents, while recovery never
        // produces an implementation, export catalog, or metadata for the failed template.
        [Test]
        public static void PugSourceGenerator_ShouldCombineDiagnosticsAcrossIncludeRecovery()
        {
            GeneratorDriver driver = CreatePugDriver
            (
                Template("Entry.pug", "include Missing.pug\ninclude Fragment.pug\nelse"),
                Template("Fragment.pug", "?\ndiv#first#second")
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_entryDeclaration),
                out _,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(4));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Id), Is.EqualTo(new[] { "PUG018", "PUG001", "PUG014", "PUG014" }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That
                    (
                        diagnostics.Select(static diagnostic => diagnostic.Location.GetLineSpan().Path),
                        Is.EqualTo
                        (
                            new[]
                            {
                                VirtualPath("Entry.pug"),
                                VirtualPath("Fragment.pug"),
                                VirtualPath("Fragment.pug"),
                                VirtualPath("Entry.pug")
                            }
                        )
                    );
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line), Is.EqualTo(new[] { 0, 0, 1, 2 }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Character), Is.EqualTo(new[] { 0, 0, 9, 0 }));
                    Assert.That(diagnostics[0].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.TemplateTokenReader_IncludeSourceResolutionFailed, "Missing.pug")));
                    Assert.That(diagnostics[2].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, "IdToken")));
                    Assert.That(diagnostics[3].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, "ElseToken")));
                    Assert.That(GeneratedSources(driver), Is.Empty);
                }
            );
        }

        // An unavailable parent layout hides dependent grammar and includes from diagnosis.
        [Test]
        public static void PugSourceGenerator_ShouldReportUnavailableCompositionWithoutParserErrors()
        {
            GeneratorDriver driver = CreatePugDriver
            (
                Template("Entry.pug", "extends Missing.pug\nblock content\n  div#first#second\n  include Hidden.pug\n  else")
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_entryDeclaration),
                out _,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            RoslynDiagnostic diagnostic = diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Id, Is.EqualTo("PUG017"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostic.GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.TemplateTokenReader_ExtendsSourceResolutionFailed, "Missing.pug")));
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(VirtualPath("Entry.pug")));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(0));
                    Assert.That(GeneratedSources(driver), Is.Empty);
                }
            );
        }

        [TestCaseSource(nameof(InvalidCases))]
        public static void PugSourceGenerator_ShouldReportExpectedErrorsForInvalidFile(string expectedFile)
        {
            string directory = Path.GetDirectoryName(expectedFile)!;

            CreateDirectoryDriver(directory).RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation
                (
                    DeclarePage
                    (
                        RelativePath
                        (
                            Path.Combine(directory, "Entry.pug")
                        )
                    ),
                    path: "InvalidGeneratorTests.cs"
                ),
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out ImmutableArray<RoslynDiagnostic> generatorDiagnostics
            );

            using MemoryStream output = new();
            EmitResult emit = augmented.Emit(output);

            RoslynDiagnostic[] errors =
            [
                ..generatorDiagnostics.Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error),
                ..emit.Diagnostics.Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error)
            ];

            IEnumerable<ExpectedDiagnostic> actualDiagnostics =
            [
                ..generatorDiagnostics
                    .Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error)
                    .Select(static diagnostic => Snapshot(diagnostic, "Generator")),
                ..emit.Diagnostics
                    .Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error)
                    .Select(static diagnostic => Snapshot(diagnostic, "Compiler"))
            ];

            ExpectedDiagnostic[]
                actual = [.. Order(actualDiagnostics)],
                expected = [.. Order(JsonSerializer.Deserialize<ExpectedDiagnostic[]>(File.ReadAllText(expectedFile))!)];

            Assert.That(actual, Is.EqualTo(expected), string.Join(Environment.NewLine, errors.Select(static diagnostic => diagnostic.ToString())));
        }
    }
}
