/********************************************************************************
* PugTests.cs                                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    using Compilation;
    using TestUtilities;

    [TestFixture]
    internal sealed partial class PugTests
    {
        private static readonly JsonSerializerOptions s_jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private static string ReadExpectedOutput(string outputFile) => File.ReadAllText(outputFile).NormalizeLineEndings().TrimEnd('\n');

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                string
                    fixtureDirectory = Path.Combine(Environment.CurrentDirectory, "Pug", "PugFiles"),
                    auxiliaryDirectory = Path.Combine(fixtureDirectory, "Auxiliary") + Path.DirectorySeparatorChar;

                IEnumerable<string> outputFiles =
                [
                    ..Directory.EnumerateFiles(fixtureDirectory, "*.html", SearchOption.AllDirectories),
                    ..Directory.EnumerateFiles(fixtureDirectory, "*.pretty", SearchOption.AllDirectories)
                ];

                foreach (string outputFile in outputFiles.OrderBy(static path => path, StringComparer.Ordinal))
                {
                    if (outputFile.StartsWith(auxiliaryDirectory, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string
                        pugFile = Path.ChangeExtension(outputFile, ".pug"),
                        jsonFile = Path.ChangeExtension(outputFile, ".json");

                    bool prettyPrint = string.Equals(Path.GetExtension(outputFile), ".pretty", StringComparison.OrdinalIgnoreCase);

                    yield return new TestCaseData(pugFile, File.Exists(jsonFile) ? jsonFile : null, outputFile, prettyPrint).SetName
                    (
                        $"{nameof(CompileFile_ShouldRenderExpectedHtml)}({pugFile.Substring(fixtureDirectory.Length + 1).Replace(Path.DirectorySeparatorChar, '/')})"
                    );
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public static async Task CompileFile_ShouldRenderExpectedHtml(string pugFile, string? jsonFile, string outputFile, bool prettyPrint)
        {
            using MemoryStream output = new();

            if (jsonFile is null)
            {
                RenderDelegate template = new TemplateCompiler(TestCompilationOptions.Default).CompileFile(pugFile);
                await template
                (
                    output,
                    RegisterFilters
                    (
                        new RenderingOptions
                        {
                            PrettyPrint = prettyPrint
                        }
                    )
                ).ConfigureAwait(false);
            }
            else
            {
                RenderDelegate<PugTestData> template = new TemplateCompiler(TestCompilationOptions.Default).CompileFile<PugTestData>(pugFile);
                using StreamReader reader = File.OpenText(jsonFile);
                string json = await reader.ReadToEndAsync().ConfigureAwait(false);
                PugTestData data = JsonSerializer.Deserialize<PugTestData>
                (
                    json,
                    s_jsonSerializerOptions
                )!;

                await template
                (
                    output,
                    RegisterFilters
                    (
                        new RenderingOptions<PugTestData>
                        {
                            Model = data,
                            PrettyPrint = prettyPrint
                        }
                    )
                ).ConfigureAwait(false);
            }

            string
                actual = Encoding.UTF8.GetString(output.ToArray()).NormalizeLineEndings(),
                expected = ReadExpectedOutput(outputFile);

            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test, Combinatorial]
        public static async Task CompileText_VoidElementShouldUseDocumentModeClosingSyntax([Values("area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr")] string name, [Values(false, true)] bool html)
        {
            string source = html ? $"doctype html\n{name}" : name;
            RenderDelegate template = new TemplateCompiler(TestCompilationOptions.Default).CompileText(source);
            using MemoryStream output = new();

            await template(output, new RenderingOptions { PrettyPrint = false }).ConfigureAwait(false);

            string expected = html ? $"<!DOCTYPE html><{name}>" : $"<{name}/>";
            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo(expected));
        }
    }
}
