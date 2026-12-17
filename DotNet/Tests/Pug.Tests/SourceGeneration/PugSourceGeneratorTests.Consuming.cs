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
        private static Func<Task<string>> CreateConsumerRenderer(Assembly assembly) => (Func<Task<string>>) Delegate.CreateDelegate
        (
            typeof(Func<Task<string>>),
            assembly
                .GetType("Consumer")!
                .GetMethod("Render", BindingFlags.Public | BindingFlags.Static)!
        );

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

        [TestCase("public new string Value = \"field\";", "Value", "<p>base</p>")]
        [TestCase("public new string Value { private get; set; }", "Value", "<p>base</p>")]
        [TestCase("public new string Value => \"derived\";", "Value", "<p>derived</p>")]
        [TestCase("public string @class => \"keyword\";", "@class", "<p>keyword</p>")]
        [TestCase("public string @await => \"contextual\";", "@await", "<p>contextual</p>")]
        public static async Task GeneratedTemplate_ShouldReadSelectedModelProperty(string member, string expression, string expected)
        {
            string source = $$"""
                using System.Threading.Tasks;
                using Pug;
                [assembly: PugTemplate("Entry.pug", typeof(Model), "Page")]
                public class Base { public string Value => "base"; }
                public sealed class Model : Base { {{member}} }
                public static class Consumer
                {
                    public static async Task<string> Render() =>
                        await Templates.Page.RenderStringAsync(new Model(), RenderOptions.Default);
                }
                """;

            Assembly assembly = EmitAndLoad
            (
                CreatePugDriver
                (
                    Template("Entry.pug", $"p= {expression}")
                ),
                CreateCompilation(source)
            );
            Func<Task<string>> render = CreateConsumerRenderer(assembly);

            Assert.That(await render().ConfigureAwait(false), Is.EqualTo(expected));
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
            Func<Task<string>> render = CreateConsumerRenderer(assembly);

            string
                actual = (await render().ConfigureAwait(false)).NormalizeLineEndings(),
                expected = (await outputReader.ReadToEndAsync().ConfigureAwait(false)).NormalizeLineEndings().TrimEnd('\n');

            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
