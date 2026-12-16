/********************************************************************************
* PugSourceGeneratorTests.Consuming.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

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
                    Template("Entry.pug", "- string value = \"<value>\";\np(title=value) Before #{value} after !{value}")
                )
                .WithUpdatedParseOptions(parseOptions),
                CreateCompilation(c_entryDeclaration, parseOptions: parseOptions)
            );

            Assert.That(driver.GetRunResult().GeneratedTrees, Is.Not.Empty);
        }

        [TestCaseSource(nameof(ConsumingCases))]
        public static async Task PugSourceGenerator_ConsumerShouldRenderExpectedHtml(string codeFile, string outputFile)
        {
            using StreamReader
                codeReader = File.OpenText(codeFile),
                outputReader = File.OpenText(outputFile);

            Assembly assembly = EmitAndLoad
            (
                CreateDirectoryDriver
                (
                    Path.GetDirectoryName(codeFile)!
                ),
                CreateCompilation
                (
                    await codeReader.ReadToEndAsync().ConfigureAwait(false),
                    codeFile
                )
            );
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
