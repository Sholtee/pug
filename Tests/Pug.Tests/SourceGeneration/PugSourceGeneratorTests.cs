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
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;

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
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Microsoft.CodeAnalysis.Compilation? augmented, out ImmutableArray<Diagnostic> diagnostics);

            Assert.That(diagnostics.Concat(augmented.GetDiagnostics()).Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error), Is.Empty);

            return driver;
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

        [Test]
        public static async Task PugSourceGenerator_TypedCatalogShouldCompileAndRenderIncludedInheritedTemplate()
        {
            const string c_source = """
                [assembly: Pug.PugTemplate("Entry.pug", typeof(PageData), "Page")]

                public sealed class PageData
                {
                    public string Name { get; set; } = "Ada";
                }

                public static class Consumer
                {
                    public static async System.Threading.Tasks.Task<string> Render()
                    {
                        using var output = new System.IO.MemoryStream();
                        await Pug.Templates.Page(output, new Pug.Options<PageData> { Data = new PageData() });
                        return System.Text.Encoding.UTF8.GetString(output.ToArray());
                    }
                }
                """;

            CSharpCompilation compilation = CreateCompilation(c_source);
            GeneratorDriver driver = CreatePugDriver
            (
                new MemoryAdditionalText(VirtualPath("Entry.pug"), "extends Layout.pug\nblock content\n  include Fragment.pug"),
                new MemoryAdditionalText(VirtualPath("Layout.pug"), "main\n  block content\n    p Default"),
                new MemoryAdditionalText(VirtualPath("Fragment.pug"), "h1= Name")
            );

            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Microsoft.CodeAnalysis.Compilation? augmented, out ImmutableArray<Diagnostic> diagnostics);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(GeneratedSources(driver).Keys, Does.Contain("Pug.Templates.Export.Page.g.cs"));
                    Assert.That(diagnostics.Concat(augmented.GetDiagnostics()).Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error), Is.Empty);
                }
            );

            using MemoryStream assemblyStream = new();
            Assert.That(augmented.Emit(assemblyStream).Success);

            Assembly assembly = Assembly.Load(assemblyStream.ToArray());
            Task<string> render = (Task<string>) assembly.GetType("Consumer")!.GetMethod("Render")!.Invoke(null, null)!;

            Assert.That(await render.ConfigureAwait(false), Is.EqualTo("<main><h1>Ada</h1></main>"));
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

            GeneratorDriver driver = CreateDriver
            (
                new PugSourceGenerator(),
                s_additionalFiles,
                CreateAnalyzerConfigOptions(s_projectDirectory)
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
