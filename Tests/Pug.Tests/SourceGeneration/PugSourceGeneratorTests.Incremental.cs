/********************************************************************************
* PugSourceGeneratorTests.Incremental.cs                                        *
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
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        private sealed class MemoryAdditionalText(string path, string content) : AdditionalText
        {
            private readonly SourceText _text = SourceText.From(content, Encoding.UTF8);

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

        private static CSharpGeneratorDriver CreateDriver(params AdditionalText[] files) => CSharpGeneratorDriver.Create
        (
            [new PugSourceGenerator().AsSourceGenerator()],
            files.ToImmutableArray(),
            CSharpParseOptions.Default,
            new TestAnalyzerConfigOptionsProvider(s_projectDirectory)
        );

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
        #endregion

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
            GeneratorDriver driver = CreateDriver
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

        [Test]
        public static void PugSourceGenerator_DuplicateExportShouldReportDiagnosticAndKeepFirstExport()
        {
            const string c_source = """
                [assembly: Pug.PugTemplate("First.pug", "Page")]
                [assembly: Pug.PugTemplate("Second.pug", "Page")]
                """;

            GeneratorDriver driver = CreateDriver
            (
                new MemoryAdditionalText(VirtualPath("First.pug"), "p First"),
                new MemoryAdditionalText(VirtualPath("Second.pug"), "p Second")
            );

            driver = driver.RunGenerators(CreateCompilation(c_source));

            GeneratorRunResult result = driver.GetRunResult().Results.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Diagnostics, Has.Length.EqualTo(1));
                    Assert.That(result.Diagnostics[0].Id, Is.EqualTo("PUG005"));
                    Assert.That(result.GeneratedSources.Count(static source => source.HintName.StartsWith("Pug.Templates.Export.", StringComparison.Ordinal)), Is.EqualTo(1));
                    Assert.That(result.GeneratedSources.Count(static source => source.HintName.StartsWith("Template_", StringComparison.Ordinal)), Is.EqualTo(1));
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

            GeneratorDriver driver = CreateDriver(new MemoryAdditionalText(VirtualPath("Entry.pug"), "if true"));
            driver = driver.RunGeneratorsAndUpdateCompilation(CreateCompilation(c_source), out Microsoft.CodeAnalysis.Compilation? augmented, out ImmutableArray<Diagnostic> diagnostics);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(2));
                    Assert.That(diagnostics.All(static diagnostic => diagnostic.Id is "PUG003"), Is.True);
                    Assert.That(GeneratedSources(driver), Is.Empty);
                    Assert.That(augmented.GetDiagnostics().Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error), Is.Empty);
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_DriverShouldRefreshEntryAndDependenciesAcrossEdits()
        {
            const string c_declaration = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]";

            CSharpCompilation compilation = CreateCompilation(c_declaration);
            MemoryAdditionalText
                entry = new(VirtualPath("Entry.pug"), "extends Layout.pug\nblock content\n  include Fragment.pug"),
                layout = new(VirtualPath("Layout.pug"), "main\n  block content"),
                fragment = new(VirtualPath("Fragment.pug"), "p First"),
                unrelated = new(VirtualPath("Unrelated.pug"), "p Unrelated");

            GeneratorDriver driver = Run(CreateDriver(entry, layout, fragment, unrelated), compilation);
            Dictionary<string, string> first = GeneratedSources(driver);
            string implementationName = first.Keys.Single(static name => name.StartsWith("Template_", StringComparison.Ordinal));
            Assert.That(first[implementationName], Does.Contain("First"));

            MemoryAdditionalText updatedFragment = new(fragment.Path, "p Second");
            driver = Run(driver.ReplaceAdditionalText(fragment, updatedFragment), compilation);
            Dictionary<string, string> second = GeneratedSources(driver);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(second[implementationName], Does.Contain("Second"));
                    Assert.That(second[implementationName], Does.Not.Contain("First"));
                    Assert.That(second["Pug.Templates.Export.Page.g.cs"], Is.EqualTo(first["Pug.Templates.Export.Page.g.cs"]));
                }
            );

            MemoryAdditionalText updatedLayout = new(layout.Path, "section\n  block content");
            driver = Run(driver.ReplaceAdditionalText(layout, updatedLayout), compilation);
            Dictionary<string, string> third = GeneratedSources(driver);
            Assert.That(third[implementationName], Does.Contain("section"));

            MemoryAdditionalText updatedEntry = new(entry.Path, "extends Layout.pug\nblock content\n  p Entry\n  include Fragment.pug");
            driver = Run(driver.ReplaceAdditionalText(entry, updatedEntry), compilation);
            Dictionary<string, string> fourth = GeneratedSources(driver);
            Assert.That(fourth[implementationName], Does.Contain("Entry"));

            driver = Run(driver.ReplaceAdditionalText(unrelated, new MemoryAdditionalText(unrelated.Path, "p Changed")), compilation);
            Dictionary<string, string> fifth = GeneratedSources(driver);
            Assert.That(fifth.OrderBy(static pair => pair.Key), Is.EqualTo(fourth.OrderBy(static pair => pair.Key)));
        }

        [Test]
        public static void PugSourceGenerator_OutputShouldBeDeterministicAcrossAdditionalFileOrder()
        {
            const string c_declaration = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]";

            MemoryAdditionalText
                entry = new(VirtualPath("Entry.pug"), "include Fragment.pug"),
                fragment = new(VirtualPath("Fragment.pug"), "p Stable");

            CSharpCompilation compilation = CreateCompilation(c_declaration);

            GeneratorDriver
                first = Run(CreateDriver(entry, fragment), compilation),
                second = Run(CreateDriver(fragment, entry), compilation);

            Assert.That
            (
                GeneratedSources(first).OrderBy(static pair => pair.Key),
                Is.EqualTo(GeneratedSources(second).OrderBy(static pair => pair.Key))
            );
        }
    }
}
