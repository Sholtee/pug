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
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;
    using Pug.Tests;

    [TestFixture]
    internal sealed partial class PugSourceGeneratorTests : SourceGenerationTestsBase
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

        private static string VirtualPath(string name) => Path.Combine(s_projectDirectory, "SourceGeneration", "Virtual", name);

        private static CSharpCompilation CreateCompilation(string source) => CSharpCompilation.Create
        (
            "Pug.Generated.Incremental.Tests",
            [CSharpSyntaxTree.ParseText(source, path: VirtualPath("Declaration.cs"))],
            s_references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        private static CSharpGeneratorDriver CreatePugDriver(params AdditionalText[] files) =>
            CreateDriver(new PugSourceGenerator(), files, CreateAnalyzerConfigOptions(s_projectDirectory));

        private static Dictionary<string, string> GeneratedSources(GeneratorDriver driver) => driver
            .GetRunResult()
            .Results.Single()
            .GeneratedSources
            .ToDictionary(static source => source.HintName, static source => source.SourceText.ToString(), StringComparer.Ordinal);

        private static GeneratorDriver Run(GeneratorDriver driver, CSharpCompilation compilation)
        {
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Microsoft.CodeAnalysis.Compilation? augmented, out ImmutableArray<RoslynDiagnostic> diagnostics);

            Assert.That(diagnostics.Concat(augmented.GetDiagnostics()).Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error), Is.Empty);

            return driver;
        }

        private static IReadOnlyCollection<MetadataReference> CreateReferences()
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());
            dependencies.AddType(typeof(PugTemplateAttribute));
            dependencies.AddType(typeof(PugTestData));
            return [.. dependencies.MetadataReferences];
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

                    Type? modelType = null;
                    if (File.Exists(jsonFile))
                        modelType = caseName.StartsWith("Dynamic/", StringComparison.OrdinalIgnoreCase) ? typeof(JsonModel) : typeof(PugTestData);

                    yield return new TestCaseData(pugFile, modelType)
                        .SetName($"{nameof(PugSourceGenerator_ShouldCompilePugTestsCase)}({caseName})");
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public static void PugSourceGenerator_ShouldCompilePugTestsCase(string pugFile, Type? modelType)
        {
            string
                templatePath = pugFile
                    .Substring(s_pugDirectory.Length + 1)
                    .Replace(Path.DirectorySeparatorChar, '/'),
                modelArgument = modelType is null ? string.Empty : $"typeof(global::{modelType.FullName}),",
                source = $"[assembly: Pug.PugTemplate({SyntaxFactory.Literal(templatePath).Text}, {modelArgument} \"Page\")]";

            GeneratorDriver driver = CreateDriver
            (
                new PugSourceGenerator(),
                s_additionalFiles,
                CreateAnalyzerConfigOptions(s_projectDirectory)
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CSharpCompilation.Create
                (
                    "Pug.Generated.Tests",
                    [CSharpSyntaxTree.ParseText(source, path: "Pug/GeneratorTests.cs")],
                    s_references,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                ),
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out ImmutableArray<RoslynDiagnostic> generatorDiagnostics
            );

            using MemoryStream output = new();
            EmitResult emit = augmented.Emit(output);

            string errors = string.Join
            (
                Environment.NewLine,
                generatorDiagnostics.Concat(emit.Diagnostics).Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().GeneratedTrees, Is.Not.Empty, errors);
                    Assert.That(generatorDiagnostics.Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error), Is.Empty, errors);
                    Assert.That(emit.Success, Is.True, errors);
                }
            );
        }
    }
}
