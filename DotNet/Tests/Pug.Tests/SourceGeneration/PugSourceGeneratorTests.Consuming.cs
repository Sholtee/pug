/********************************************************************************
* PugSourceGeneratorTests.Consuming.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration.Tests
{
    using TestUtilities;

    internal sealed partial class PugSourceGeneratorTests
    {
        public static IEnumerable<TestCaseData> ConsumingCases
        {
            get
            {
                string fixtureDirectory = Path.Combine(s_projectDirectory, "SourceGeneration", "PugFiles", "Consuming");

                foreach (string codeFile in Directory.EnumerateFiles(fixtureDirectory, "*.code", SearchOption.AllDirectories).OrderBy(static path => path, StringComparer.Ordinal))
                {
                    string caseName = codeFile
                        .Substring(fixtureDirectory.Length + 1)
                        .Replace(Path.DirectorySeparatorChar, '/');

                    yield return new TestCaseData(codeFile, Path.ChangeExtension(codeFile, ".html")).SetName
                    (
                        $"{nameof(PugSourceGenerator_ConsumerShouldRenderExpectedHtml)}({caseName})"
                    );
                }
            }
        }

        // Source generators serialize and reparse helper calls using the consumer's language version.
        [TestCase(LanguageVersion.CSharp8)]
        [TestCase(LanguageVersion.CSharp12)]
        [TestCase(LanguageVersion.CSharp13)]
        public static void PugSourceGenerator_ShouldCompileRuntimeHelperCallsAcrossLanguageVersions(LanguageVersion languageVersion)
        {
            CSharpParseOptions parseOptions = new(languageVersion);
            GeneratorDriver driver = Run
            (
                CreatePugDriver
                (
                    new MemoryAdditionalText
                    (
                        VirtualPath("Entry.pug"),
                        "- string value = \"<value>\";\np(title=value) Before #{value} after !{value}"
                    )
                )
                .WithUpdatedParseOptions(parseOptions),
                CSharpCompilation.Create
                (
                    "Pug.Generated.LanguageVersion.Tests",
                    [
                        CSharpSyntaxTree.ParseText
                        (
                            "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]",
                            parseOptions,
                            path: VirtualPath("Declaration.cs")
                        )
                    ],
                    s_references,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                )
            );

            Assert.That(driver.GetRunResult().GeneratedTrees, Is.Not.Empty);
        }

        [TestCaseSource(nameof(ConsumingCases))]
        public static async Task PugSourceGenerator_ConsumerShouldRenderExpectedHtml(string codeFile, string outputFile)
        {
            using StreamReader
                codeReader = File.OpenText(codeFile),
                outputReader = File.OpenText(outputFile);

            GeneratorDriver driver = CreatePugDriver
            (
                [
                    ..Directory
                        .EnumerateFiles(Path.GetDirectoryName(codeFile)!, "*.pug", SearchOption.AllDirectories)
                        .OrderBy(static path => path, StringComparer.Ordinal)
                        .Select(static path => new FileAdditionalText(path))
                ]
            )
            .RunGeneratorsAndUpdateCompilation
            (
                CSharpCompilation.Create
                (
                    $"Pug.Generated.Consumer.{Guid.NewGuid():N}",
                    [CSharpSyntaxTree.ParseText(await codeReader.ReadToEndAsync().ConfigureAwait(false), path: codeFile)],
                    s_references,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                ),
                out Microsoft.CodeAnalysis.Compilation? augmented,
                out ImmutableArray<RoslynDiagnostic> diagnostics
            );

            using MemoryStream assemblyStream = new();
            EmitResult emit = augmented.Emit(assemblyStream);

            string errors = string.Join
            (
                Environment.NewLine,
                diagnostics.Concat(emit.Diagnostics).Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error)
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

            Assembly assembly = Assembly.Load(assemblyStream.ToArray());
            Func<Task<string>> render = (Func<Task<string>>) Delegate.CreateDelegate
            (
                typeof(Func<Task<string>>),
                assembly.GetType("Consumer")!.GetMethod("Render", BindingFlags.Public | BindingFlags.Static)!
            );

            string
                actual = (await render().ConfigureAwait(false)).NormalizeLineEndings(),
                expected = (await outputReader.ReadToEndAsync().ConfigureAwait(false)).NormalizeLineEndings().TrimEnd('\n');

            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
