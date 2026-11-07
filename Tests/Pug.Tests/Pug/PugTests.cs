/********************************************************************************
* PugTests.cs                                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            string actual;

            if (jsonFile is null)
            {
                CompilationResult<EmptyModel> result = new TemplateCompiler(TestCompilationOptions.Default).CompileFile<EmptyModel>(pugFile);
                Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

                AsyncRenderDelegate<EmptyModel> template = result.RenderDelegate!;
                actual = await template.RenderStringAsync
                (
                    EmptyModel.Instance,
                    RegisterFilters
                    (
                        new RenderOptions
                        {
                            PrettyPrint = prettyPrint
                        }
                    )
                ).ConfigureAwait(false);
            }
            else
            {
                CompilationResult<PugTestData> result = new TemplateCompiler(TestCompilationOptions.Default).CompileFile<PugTestData>(pugFile);
                Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

                AsyncRenderDelegate<PugTestData> template = result.RenderDelegate!;
                using StreamReader reader = File.OpenText(jsonFile);
                string json = await reader.ReadToEndAsync().ConfigureAwait(false);
                PugTestData data = JsonSerializer.Deserialize<PugTestData>
                (
                    json,
                    s_jsonSerializerOptions
                )!;

                actual = await template.RenderStringAsync
                (
                    data,
                    RegisterFilters
                    (
                        new RenderOptions
                        {
                            PrettyPrint = prettyPrint
                        }
                    )
                ).ConfigureAwait(false);
            }

            string expected = ReadExpectedOutput(outputFile);

            Assert.That(actual.NormalizeLineEndings(), Is.EqualTo(expected));
        }

        [Test, Combinatorial]
        public static async Task CompileText_VoidElementShouldUseDocumentModeClosingSyntax([Values("area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr")] string name, [Values(false, true)] bool html)
        {
            string source = html ? $"doctype html\n{name}" : name;
            AsyncRenderDelegate<EmptyModel> template = new TemplateCompiler(TestCompilationOptions.Default).CompileText<EmptyModel>(source).RenderDelegate!;
            string actual = await template.RenderStringAsync(EmptyModel.Instance, new RenderOptions { PrettyPrint = false }).ConfigureAwait(false);

            string expected = html ? $"<!DOCTYPE html><{name}>" : $"<{name}/>";
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public static async Task CompileText_ShouldLookUpFiltersInAssignedRegistry()
        {
            AsyncRenderDelegate<EmptyModel> template = new TemplateCompiler(TestCompilationOptions.Default)
                .CompileText<EmptyModel>(":markdown\n:MARKDOWN")
                .RenderDelegate!;
            Dictionary<string, AsyncFilterDelegate> filters = new(StringComparer.Ordinal);
            RenderOptions options = new() { Filters = filters };
            filters["markdown"] = static _ => new ValueTask<string>("first");
            filters["MARKDOWN"] = static _ => new ValueTask<string>("second");

            string actual = await template.RenderStringAsync(EmptyModel.Instance, options).ConfigureAwait(false);

            Assert.That(actual, Is.EqualTo("firstsecond"));
        }
    }
}
