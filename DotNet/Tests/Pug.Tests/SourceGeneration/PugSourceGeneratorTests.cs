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
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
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
        private const string
            c_entryDeclaration = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]",
            c_otherDeclaration = "[assembly: Pug.PugTemplate(\"Other.pug\", \"Other\")]",
            c_entryAndOtherDeclarations = c_entryDeclaration + "\n" + c_otherDeclaration;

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
                .Select(ReadFile)
        ];

        private static readonly IReadOnlyCollection<MetadataReference> s_references = CreateReferences();

        private static MemoryAdditionalText ReadFile(string path) => new
        (
            path,
            File.ReadAllText(path)
        );

        private static MemoryAdditionalText Template(string name, string? content) => new
        (
            VirtualPath(name),
            content
        );

        private static string VirtualPath(string name) => Path.Combine(s_projectDirectory, "SourceGeneration", "Virtual", name);

        private static CSharpCompilation CreateCompilation(string source, string? path = null, CSharpParseOptions? parseOptions = null) => CSharpCompilation.Create
        (
            "Pug.Generated.Incremental.Tests",
            [
                CSharpSyntaxTree.ParseText
                (
                    source,
                    parseOptions,
                    path: path ?? VirtualPath("Declaration.cs")
                )
            ],
            s_references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        private static CSharpGeneratorDriver CreatePugDriver(params IEnumerable<AdditionalText> files) => CreateDriver
        (
            new PugSourceGenerator(),
            files,
            CreateAnalyzerConfigOptions(s_projectDirectory)
        );

        private static CSharpGeneratorDriver CreateDirectoryDriver(string directory) => CreatePugDriver
        (
            Directory
                .EnumerateFiles(directory, "*.pug", SearchOption.AllDirectories)
                .OrderBy(static path => path, StringComparer.Ordinal)
                .Select(ReadFile)
        );

        private static string DeclarePage(string templatePath, Type? modelType = null)
        {
            string modelArgument = modelType is null || modelType == typeof(EmptyModel) ? string.Empty : $"typeof(global::{modelType.FullName}), ";
            return $"[assembly: Pug.PugTemplate({SyntaxFactory.Literal(templatePath).Text}, {modelArgument}\"Page\")]";
        }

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

        /// <summary>Checks that the generator produced source and that the consumer compiles without errors.</summary>
        private static void Emit(GeneratorDriver driver, CSharpCompilation compilation, Stream output)
        {
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Microsoft.CodeAnalysis.Compilation augmented, out ImmutableArray<RoslynDiagnostic> diagnostics);
            EmitResult emit = augmented.Emit(output);
            string errors = string.Join
            (
                Environment.NewLine,
                diagnostics
                    .Concat(emit.Diagnostics)
                    .Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().GeneratedTrees, Is.Not.Empty, errors);
                    Assert.That(diagnostics.Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error), Is.Empty, errors);
                    Assert.That(emit.Success, Is.True, errors);
                }
            );
        }

        private static Assembly EmitAndLoad(GeneratorDriver driver, CSharpCompilation compilation)
        {
            using MemoryStream output = new();
            Emit
            (
                driver,
                compilation.WithAssemblyName($"Pug.Generated.Consumer.{Guid.NewGuid():N}"),
                output
            );
            return Assembly.Load
            (
                output.ToArray()
            );
        }

        /// <summary>Compiles a single template and returns the delegate exposed by the generated catalog.</summary>
        private static AsyncRenderDelegate<TModel> CreateRenderer<TModel>(string template) where TModel : notnull
        {
            string source = DeclarePage
            (
                "Entry.pug",
                typeof(TModel)
            );
            Assembly assembly = EmitAndLoad
            (
                CreatePugDriver
                (
                    Template("Entry.pug", template)
                ),
                CreateCompilation(source)
            );
            return (AsyncRenderDelegate<TModel>) assembly
                .GetType("Pug.Templates")!
                .GetProperty("Page")!
                .GetValue(null)!;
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
            string templatePath = pugFile
                .Substring(s_pugDirectory.Length + 1)
                .Replace(Path.DirectorySeparatorChar, '/');

            using MemoryStream output = new();
            Emit
            (
                CreatePugDriver(s_additionalFiles),
                CreateCompilation
                (
                    DeclarePage(templatePath, modelType),
                    path: "Pug/GeneratorTests.cs"
                ),
                output
            );
        }
    }
}
