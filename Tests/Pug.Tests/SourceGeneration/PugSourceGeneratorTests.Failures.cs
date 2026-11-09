/********************************************************************************
* PugSourceGeneratorTests.Failures.cs                                           *
*                                                                               *
* Author: Denes Solti                                                           *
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
                foreach (string expectedFile in Directory.EnumerateFiles(s_invalidFixtureDirectory, "Expected.errors.json", SearchOption.AllDirectories).OrderBy(static path => path, StringComparer.Ordinal))
                {
                    string caseName = Path.GetDirectoryName(expectedFile)!.Substring(s_invalidFixtureDirectory.Length + 1).Replace(Path.DirectorySeparatorChar, '/');

                    yield return new TestCaseData(expectedFile).SetName
                    (
                        $"{nameof(PugSourceGenerator_ShouldReportExpectedErrorsForInvalidFile)}({caseName})"
                    );
                }
            }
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
                new MemoryAdditionalText(VirtualPath("First.pug"), "p First"),
                new MemoryAdditionalText(VirtualPath("Second.pug"), "p Second")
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
        public static void PugSourceGenerator_ShouldPreserveConsumerAccessibilityRules()
        {
            const string c_source = """
                [assembly: Pug.PugTemplate("Entry.pug", "Page")]
                public static class PageData
                {
                    private static string ReadHeading() => "Private";
                }
                """;

            CreatePugDriver
            (
                new MemoryAdditionalText(VirtualPath("Entry.pug"), "h1= PageData.ReadHeading()")
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_source),
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out _
            );

            Assert.That(augmented.GetDiagnostics(), Has.Some.Property(nameof(RoslynDiagnostic.Id)).EqualTo("CS0122"));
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
                new MemoryAdditionalText(VirtualPath("Entry.pug"), "if true")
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

        [TestCase("?", "PUG001", 3)]
        [TestCase("if\n  p Body", "CS1733", 4)]
        public static void PugSourceGenerator_ShouldReportParserErrorsAfterCompositionDiagnostics(string damaged, string upstreamCode, int lastErrorLine)
        {
            const string c_source = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]";
            GeneratorDriver driver = CreatePugDriver
            (
                new MemoryAdditionalText
                (
                    VirtualPath("Entry.pug"),
                    "div#first#second\n" + damaged + "\np Valid\nelse"
                )
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_source),
                out _,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(3));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Id), Is.EqualTo(new[] { upstreamCode, "PUG014", "PUG014" }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location.GetLineSpan().Path), Is.All.EqualTo(VirtualPath("Entry.pug")));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line), Is.EqualTo(new[] { 1, 0, lastErrorLine }));
                    Assert.That(GeneratedSources(driver), Is.Empty);
                }
            );
        }

        // Diagnostic discovery order spans both source documents, while recovery never
        // produces an implementation, export catalog, or metadata for the failed template.
        [Test]
        public static void PugSourceGenerator_ShouldCombineDiagnosticsAcrossIncludeRecovery()
        {
            const string c_source = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]";
            GeneratorDriver driver = CreatePugDriver
            (
                new MemoryAdditionalText
                (
                    VirtualPath("Entry.pug"),
                    "include Missing.pug\ninclude Fragment.pug\nelse"
                ),
                new MemoryAdditionalText
                (
                    VirtualPath("Fragment.pug"),
                    "?\ndiv#first#second"
                )
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_source),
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
            const string c_source = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]";
            GeneratorDriver driver = CreatePugDriver
            (
                new MemoryAdditionalText
                (
                    VirtualPath("Entry.pug"),
                    "extends Missing.pug\nblock content\n  div#first#second\n  include Hidden.pug\n  else"
                )
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CreateCompilation(c_source),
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
            string source = $"[assembly: Pug.PugTemplate({SyntaxFactory.Literal(RelativePath(Path.Combine(Path.GetDirectoryName(expectedFile)!, "Entry.pug"))).Text}, \"Page\")]";

            CreateDriver
            (
                new PugSourceGenerator(),
                [
                    ..Directory
                        .EnumerateFiles
                        (
                            Path.GetDirectoryName(expectedFile)!,
                            "*.pug",
                            SearchOption.AllDirectories
                        )
                        .OrderBy(static path => path, StringComparer.Ordinal)
                        .Select(static path => (AdditionalText) new FileAdditionalText(path))
                ],
                CreateAnalyzerConfigOptions(s_projectDirectory)
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CSharpCompilation.Create
                (
                    "Pug.Generated.Invalid.Tests",
                    [CSharpSyntaxTree.ParseText(source, path: "InvalidGeneratorTests.cs")],
                    s_references,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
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
