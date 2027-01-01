/********************************************************************************
* PugTests.cs                                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
        #region Private
        // Referenced fixture sources remain unchanged throughout the test run.
        private static readonly TemplateCompiler s_compiler = new(TestCompilationOptions.Default);

        private static readonly JsonSerializerOptions s_jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        /// <summary>Discovers template, JSON, and expected-output companions for one model source.</summary>
        private static IEnumerable<TestCaseData> GetCases(string directory, params string[] excludedDirectories)
        {
            string
                fixtureDirectory = Path.Combine(Environment.CurrentDirectory, "Pug", "PugFiles"),
                caseDirectory = Path.Combine(fixtureDirectory, directory);

            string[] excludedPaths = excludedDirectories
                .Select
                (
                    excluded => Path.Combine(caseDirectory, excluded) + Path.DirectorySeparatorChar
                )
                .ToArray();

            IEnumerable<string> outputFiles = Directory
                .EnumerateFiles(caseDirectory, "*", SearchOption.AllDirectories)
                .Where
                (
                    static path =>
                        path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                        path.EndsWith(".pretty", StringComparison.OrdinalIgnoreCase)
                );

            foreach (string outputFile in outputFiles.OrderBy(static path => path, StringComparer.Ordinal))
            {
                if
                (
                    excludedPaths.Any
                    (
                        excluded => outputFile.StartsWith(excluded, StringComparison.OrdinalIgnoreCase)
                    )
                )
                    continue;

                string
                    pugFile = Path.ChangeExtension(outputFile, ".pug"),
                    jsonFile = Path.ChangeExtension(outputFile, ".json");
                bool prettyPrint = string.Equals(Path.GetExtension(outputFile), ".pretty", StringComparison.OrdinalIgnoreCase);

                string caseName = pugFile
                    .Substring(fixtureDirectory.Length + 1)
                    .Replace(Path.DirectorySeparatorChar, '/');

                yield return new TestCaseData
                (
                    pugFile,
                    File.Exists(jsonFile) ? jsonFile : null,
                    outputFile,
                    prettyPrint
                )
                .SetName($"{{m}}({caseName})");
            }
        }

        private static string ReadExpectedOutput(string outputFile) => File.ReadAllText(outputFile).NormalizeLineEndings().TrimEnd('\n');

        /// <summary>Compiles and renders a file with the same options for typed and dynamic models.</summary>
        private static async Task<string> RenderFileAsync<TModel>(string pugFile, TModel model, bool prettyPrint) where TModel : notnull
        {
            CompilationResult<TModel> result = s_compiler.CompileFile<TModel>(pugFile);
            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            return await result.RenderDelegate!.RenderStringAsync
            (
                model,
                RegisterFilters
                (
                    new RenderOptions
                    {
                        PrettyPrint = prettyPrint
                    }
                )
            ).ConfigureAwait(false);
        }
        #endregion

        public static IEnumerable<TestCaseData> Cases => GetCases
        (
            string.Empty,
            "Auxiliary",
            "Dynamic"
        );

        [TestCaseSource(nameof(Cases))]
        public static async Task CompileFile_ShouldRenderExpectedHtml(string pugFile, string? jsonFile, string outputFile, bool prettyPrint)
        {
            string actual;

            if (jsonFile is null)
                actual = await RenderFileAsync(pugFile, EmptyModel.Instance, prettyPrint).ConfigureAwait(false);
            else
            {
                using StreamReader reader = File.OpenText(jsonFile);
                string json = await reader.ReadToEndAsync().ConfigureAwait(false);
                PugTestData data = JsonSerializer.Deserialize<PugTestData>
                (
                    json,
                    s_jsonSerializerOptions
                )!;

                actual = await RenderFileAsync(pugFile, data, prettyPrint).ConfigureAwait(false);
            }

            string expected = ReadExpectedOutput(outputFile);

            Assert.That(actual.NormalizeLineEndings(), Is.EqualTo(expected));
        }

        [TestCase("if false: p No\nelse:\tp Yes", "<p>Yes</p>")]
        [TestCase("case 1\n  when 0: p No\n  default:\tp Yes", "<p>Yes</p>")]
        [TestCase("p #[span:\tstrong\tYes]", "<p><span><strong>Yes</strong></span></p>")]
        [TestCase("p\t\tYes", "<p>\tYes</p>")]
        [TestCase("p\n  |\tYes", "<p>Yes</p>")]
        [TestCase("p\n  |\t\tYes", "<p>\tYes</p>")]
        public static async Task CompileText_ShouldDistinguishTabSeparatorsFromLiteralTabs(string source, string expected)
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>(source);
            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            string html = await result.RenderDelegate!
                .RenderStringAsync(EmptyModel.Instance, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        [TestCase("if true: if false: p Body", "<p>Inner</p>")]
        [TestCase("if false: if true: p Body", "<p>Outer</p>")]
        [TestCase("if true: each (int item) in new int[0]: p Body", "<p>Inner</p>")]
        [TestCase("if false: each (int item) in new int[0]: p Body", "<p>Outer</p>")]
        public static async Task CompileText_ShouldBindSuccessiveElseBranchesFromInsideOut(string firstLine, string expected)
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>($"{firstLine}\nelse: p Inner\nelse: p Outer");
            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            string html = await result.RenderDelegate!
                .RenderStringAsync(EmptyModel.Instance, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        [Test, Combinatorial]
        public static async Task CompileText_VoidElementShouldUseDocumentModeClosingSyntax([Values("area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source", "track", "wbr")] string name, [Values(false, true)] bool html)
        {
            string source = html ? $"doctype html\n{name}" : name;
            AsyncRenderDelegate<EmptyModel> template = s_compiler.CompileText<EmptyModel>(source).RenderDelegate!;
            string actual = await template.RenderStringAsync(EmptyModel.Instance, new RenderOptions { PrettyPrint = false }).ConfigureAwait(false);

            string expected = html ? $"<!DOCTYPE html><{name}>" : $"<{name}/>";
            Assert.That(actual, Is.EqualTo(expected));
        }

        [TestCase("doctype html\n// menu -- desktop\nnav Links", "<!DOCTYPE html><!-- menu -- desktop--><nav>Links</nav>")]
        [TestCase("doctype html\n// menu -\nnav Links", "<!DOCTYPE html><!-- menu ---><nav>Links</nav>")]
        [TestCase("doctype xml\n// menu - desktop", "<?xml version=\"1.0\" encoding=\"utf-8\" ?><!-- menu - desktop-->")]
        [TestCase("html\n  // menu - desktop\n  nav Links", "<html>\n  <!-- menu - desktop-->\n  <nav>Links</nav>\n</html>", true)]
        [TestCase("html\n  // menu -- desktop\n  nav Links", "<html>\n  <!-- menu -- desktop-->\n  <nav>Links</nav>\n</html>", true)]
        [TestCase("doctype html\n// menu -\nnav Links", "<!DOCTYPE html>\n<!-- menu --->\n<nav>Links</nav>", true)]
        public static async Task CompileText_ShouldPreserveCommentHyphens(string source, string expected, bool prettyPrint = false)
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>(source);
            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            RenderOptions options = new() { PrettyPrint = prettyPrint };
            string html = await result.RenderDelegate!
                .RenderStringAsync(EmptyModel.Instance, options)
                .ConfigureAwait(false);

            Assert.That(html.NormalizeLineEndings(), Is.EqualTo(expected));
        }

        [TestCase("p(title=\"ok\"`\n  /*note*/)", "<p title=\"ok\"></p>")]
        [TestCase("div(x=1`\r\n  `\r\n  )", "<div x=\"1\"></div>")]
        [TestCase("p #{1`\n  /*note*/}", "<p>1</p>")]
        [TestCase("if true`\r\n  /*note*/: p Yes", "<p>Yes</p>")]
        [TestCase("p= 1`\n  // note\np End", "<p>1</p><p>End</p>")]
        public static async Task CompileText_ShouldRenderContinuedExpressions(string source, string expected)
        {
            CompilationResult<EmptyModel> result = s_compiler.CompileText<EmptyModel>(source);
            Assert.That(result.IsSuccess, Is.True, string.Join("\n", result.Diagnostics));

            string html = await result.RenderDelegate!
                .RenderStringAsync(EmptyModel.Instance, RenderOptions.Default)
                .ConfigureAwait(false);

            Assert.That(html, Is.EqualTo(expected));
        }

        [TestCase(false, "firstsecond")]
        [TestCase(true, "secondsecond")]
        public static async Task CompileText_ShouldLookUpFiltersInAssignedRegistry(bool ignoreCase, string expected)
        {
            AsyncRenderDelegate<EmptyModel> template = s_compiler
                .CompileText<EmptyModel>(":markdown\n:MARKDOWN")
                .RenderDelegate!;

            Dictionary<string, AsyncFilterDelegate> filters = new
            (
                ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal
            );

            RenderOptions options = new()
            {
                Filters = filters
            };

            filters["markdown"] = static _ => new ValueTask<string>("first");
            filters["MARKDOWN"] = static _ => new ValueTask<string>("second");

            string actual = await template.RenderStringAsync(EmptyModel.Instance, options).ConfigureAwait(false);

            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
