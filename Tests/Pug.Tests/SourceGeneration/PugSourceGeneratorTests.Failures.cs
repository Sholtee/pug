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

namespace Pug.SourceGeneration.Tests
{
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

        private static ExpectedDiagnostic Snapshot(Diagnostic diagnostic, string phase)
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
                        $"{nameof(PugSourceGenerator_ShouldReportExpectedDiagnosticsForInvalidFile)}({caseName})"
                    );
                }
            }
        }

        [TestCaseSource(nameof(InvalidCases))]
        public static void PugSourceGenerator_ShouldReportExpectedDiagnosticsForInvalidFile(string expectedFile)
        {
            string
                fixtureDirectory = Path.GetDirectoryName(expectedFile)!,
                templatePath = RelativePath(Path.Combine(fixtureDirectory, "Entry.pug")),
                source = $"[assembly: Pug.PugTemplate({SyntaxFactory.Literal(templatePath).Text}, \"Page\")]";

            CSharpCompilation compilation = CSharpCompilation.Create
            (
                "Pug.Generated.Invalid.Tests",
                [CSharpSyntaxTree.ParseText(source, path: "InvalidGeneratorTests.cs")],
                s_references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            );

            ImmutableArray<AdditionalText> additionalFiles =
            [
                ..Directory
                    .EnumerateFiles(fixtureDirectory, "*.pug", SearchOption.AllDirectories)
                    .OrderBy(static path => path, StringComparer.Ordinal)
                    .Select(static path => (AdditionalText) new FileAdditionalText(path))
            ];

            GeneratorDriver driver = CSharpGeneratorDriver.Create
            (
                [new PugSourceGenerator().AsSourceGenerator()],
                additionalFiles,
                CSharpParseOptions.Default,
                new TestAnalyzerConfigOptionsProvider(s_projectDirectory)
            );

            driver.RunGeneratorsAndUpdateCompilation
            (
                compilation,
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out ImmutableArray<Diagnostic> generatorDiagnostics
            );

            using MemoryStream output = new();
            EmitResult emit = augmented.Emit(output);

            Diagnostic[] errors =
            [
                ..generatorDiagnostics.Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error),
                ..emit.Diagnostics.Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)
            ];

            IEnumerable<ExpectedDiagnostic> actualDiagnostics =
            [
                ..generatorDiagnostics
                    .Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)
                    .Select(static diagnostic => Snapshot(diagnostic, "Generator")),
                ..emit.Diagnostics
                    .Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)
                    .Select(static diagnostic => Snapshot(diagnostic, "Compiler"))
            ];

            ExpectedDiagnostic[]
                actual = [.. Order(actualDiagnostics)],
                expected = [.. Order(JsonSerializer.Deserialize<ExpectedDiagnostic[]>(File.ReadAllText(expectedFile))!)];

            Assert.That(actual, Is.EqualTo(expected), string.Join(Environment.NewLine, errors.Select(static diagnostic => diagnostic.ToString())));
        }
    }
}
