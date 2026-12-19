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
        private const string
            c_entryDeclaration = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]",
            c_otherDeclaration = "[assembly: Pug.PugTemplate(\"Other.pug\", \"Other\")]",
            c_entryAndOtherDeclarations = c_entryDeclaration + "\n" + c_otherDeclaration;

        private static readonly string s_projectDirectory = Environment.CurrentDirectory;

        private static readonly IReadOnlyCollection<MetadataReference> s_references = CreateReferences();

        /// <summary>Reads a fixture file into memory and preserves its path for the generator.</summary>
        private static MemoryAdditionalText ReadFile(string path) => new
        (
            path,
            File.ReadAllText(path)
        );

        /// <summary>Creates a virtual file. A <see langword="null"/> value simulates an unreadable input.</summary>
        private static MemoryAdditionalText Template(string name, string? content) => new
        (
            VirtualPath(name),
            content
        );

        /// <summary>Builds a path in the directory shared by virtual templates and their C# declarations.</summary>
        private static string VirtualPath(string name) => Path.Combine(s_projectDirectory, "SourceGeneration", "Virtual", name);

        /// <summary>Creates a consumer library compilation from a single C# source file.</summary>
        /// <remarks>By default, the declaration shares the virtual directory with the template files.</remarks>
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
#if NETFRAMEWORK
                // Match the SDK default when net48 redirects Pug's System.Threading.Tasks.Extensions reference.
                .WithSpecificDiagnosticOptions
                (
                    [new KeyValuePair<string, ReportDiagnostic>("CS1702", ReportDiagnostic.Suppress)]
                )
#endif
        );

        /// <summary>Configures the Pug generator with the supplied additional files and the test project directory.</summary>
        private static CSharpGeneratorDriver CreatePugDriver(params IEnumerable<AdditionalText> files) => CreateDriver
        (
            new PugSourceGenerator(),
            files,
            CreateAnalyzerConfigOptions(s_projectDirectory)
        );

        /// <summary>Creates a driver with all <c>.pug</c> files in the directory tree in ordinal path order.</summary>
        private static CSharpGeneratorDriver CreateDirectoryDriver(string directory) => CreatePugDriver
        (
            Directory
                .EnumerateFiles(directory, "*.pug", SearchOption.AllDirectories)
                .OrderBy(static path => path, StringComparer.Ordinal)
                .Select(ReadFile)
        );

        /// <summary>Returns the assembly attribute that exports <paramref name="templatePath"/> as <c>Page</c>.</summary>
        /// <remarks>Omitting <paramref name="modelType"/> or passing <see cref="EmptyModel"/> selects the default model.</remarks>
        private static string DeclarePage(string templatePath, Type? modelType = null)
        {
            string modelArgument = modelType is null || modelType == typeof(EmptyModel) ? string.Empty : $"typeof(global::{modelType.FullName}), ";
            return $"[assembly: Pug.PugTemplate({SyntaxFactory.Literal(templatePath).Text}, {modelArgument}\"Page\")]";
        }

        /// <summary>Maps case-sensitive hint names to the source text produced by the last generator run.</summary>
        private static Dictionary<string, string> GeneratedSources(GeneratorDriver driver) => driver
            .GetRunResult()
            .Results.Single()
            .GeneratedSources
            .ToDictionary(static source => source.HintName, static source => source.SourceText.ToString(), StringComparer.Ordinal);

        /// <summary>Asserts that generation and compilation report no errors and returns the updated driver.</summary>
        /// <remarks>Pass the returned driver to the next run to preserve incremental generator state.</remarks>
        private static GeneratorDriver Run(GeneratorDriver driver, CSharpCompilation compilation)
        {
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Microsoft.CodeAnalysis.Compilation? augmented, out ImmutableArray<RoslynDiagnostic> diagnostics);

            Assert.That(diagnostics.Concat(augmented.GetDiagnostics()).Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error), Is.Empty);

            return driver;
        }

        /// <summary>
        /// Writes the consumer assembly to <paramref name="output"/>. Asserts that the generator produced
        /// source and that both generation and emission completed without errors.
        /// </summary>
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

        /// <summary>Emits and loads the consumer under a unique assembly name so multiple versions can coexist.</summary>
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

        /// <summary>Collects the framework, Pug and test model references used by consumer compilations.</summary>
        private static IReadOnlyCollection<MetadataReference> CreateReferences()
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());
            dependencies.AddType(typeof(PugTemplateAttribute));
            dependencies.AddType(typeof(PugTestData));
            return [.. dependencies.MetadataReferences];
        }
    }
}
