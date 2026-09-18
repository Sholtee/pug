/********************************************************************************
* PugSourceGeneratorTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        private static readonly string
            s_projectDirectory = Environment.CurrentDirectory,
            s_pugDirectory = Path.Combine(s_projectDirectory, "Pug"),
            s_fixtureDirectory = Path.Combine(s_pugDirectory, "PugFiles"),
            s_auxiliaryDirectory = Path.Combine(s_fixtureDirectory, "Auxiliary") + Path.DirectorySeparatorChar,
            s_invalidFixtureDirectory = Path.Combine(s_projectDirectory, "SourceGeneration", "PugFiles", "Invalid");

        private static readonly ImmutableArray<AdditionalText> s_additionalFiles =
        [
            ..Directory
                .EnumerateFiles(s_fixtureDirectory, "*", SearchOption.AllDirectories)
                .Where(static path => Path.GetExtension(path) is ".pug" || path.StartsWith(s_auxiliaryDirectory, StringComparison.OrdinalIgnoreCase))
                .Select(static path => (AdditionalText) new FileAdditionalText(path))
        ];

        private static readonly IReadOnlyCollection<MetadataReference> s_references = CreateReferences();

        private sealed class FileAdditionalText(string path) : AdditionalText
        {
            private readonly SourceText _text = SourceText.From(File.ReadAllText(path), Encoding.UTF8);

            public override string Path { get; } = path;

            public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
        }

        private sealed class TestAnalyzerConfigOptions(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
        {
            public override IEnumerable<string> Keys => values.Keys;

            public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value!);
        }

        private sealed class TestAnalyzerConfigOptionsProvider(string projectDirectory) : AnalyzerConfigOptionsProvider
        {
            private readonly AnalyzerConfigOptions _options = new TestAnalyzerConfigOptions
            (
                new Dictionary<string, string>
                {
                    ["build_property.MSBuildProjectDirectory"] = projectDirectory
                }
            );

            public override AnalyzerConfigOptions GlobalOptions => _options;

            public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _options;

            public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _options;
        }

        private static IReadOnlyCollection<MetadataReference> CreateReferences()
        {
            DependencyCollector dependencies = DependencyCollector.CreateDefault();
            dependencies.AddType(typeof(PugTemplateAttribute));
            dependencies.AddType(typeof(Pug.Tests.PugTestData));
            return dependencies.References;
        }
        #endregion

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                foreach (string pugFile in Directory.EnumerateFiles(s_fixtureDirectory, "*.pug", SearchOption.AllDirectories).OrderBy(static path => path, StringComparer.Ordinal))
                {
                    if (pugFile.StartsWith(s_auxiliaryDirectory, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string
                        jsonFile = Path.ChangeExtension(pugFile, ".json"),
                        caseName = pugFile
                            .Substring(s_fixtureDirectory.Length + 1)
                            .Replace(Path.DirectorySeparatorChar, '/');

                    yield return new TestCaseData(pugFile, File.Exists(jsonFile) ? jsonFile : null).SetName
                    (
                        $"{nameof(PugSourceGenerator_ShouldCompilePugTestsCase)}({caseName})"
                    );
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public static void PugSourceGenerator_ShouldCompilePugTestsCase(string pugFile, string? jsonFile)
        {
            string
                templatePath = pugFile
                    .Substring(s_pugDirectory.Length + 1)
                    .Replace(Path.DirectorySeparatorChar, '/'),
                dataType = jsonFile is null ? "" : "typeof(Pug.Tests.PugTestData),",
                source = $"[assembly: Pug.PugTemplate({SyntaxFactory.Literal(templatePath).Text}, {dataType} \"Page\")]";

            CSharpCompilation compilation = CSharpCompilation.Create
            (
                "Pug.Generated.Tests",
                [CSharpSyntaxTree.ParseText(source, path: "Pug/GeneratorTests.cs")],
                s_references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            );

            GeneratorDriver driver = CSharpGeneratorDriver.Create
            (
                [new PugSourceGenerator().AsSourceGenerator()],
                s_additionalFiles,
                CSharpParseOptions.Default,
                new TestAnalyzerConfigOptionsProvider(s_projectDirectory)
            );

            driver = driver.RunGeneratorsAndUpdateCompilation
            (
                compilation,
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out ImmutableArray<Diagnostic> generatorDiagnostics
            );

            using MemoryStream output = new();
            EmitResult emit = augmented.Emit(output);

            string errors = string.Join
            (
                Environment.NewLine,
                generatorDiagnostics.Concat(emit.Diagnostics).Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().GeneratedTrees, Is.Not.Empty, errors);
                    Assert.That(generatorDiagnostics.Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error), Is.Empty, errors);
                    Assert.That(emit.Success, Is.True, errors);
                }
            );
        }
    }
}
