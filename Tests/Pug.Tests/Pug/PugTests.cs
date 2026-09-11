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

        private static string ReadExpectedHtml(string htmlFile) => File.ReadAllText(htmlFile).NormalizeLineEndings().TrimEnd('\n');

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                string
                    fixtureDirectory = Path.Combine(Environment.CurrentDirectory, "Pug", "PugFiles"),
                    auxiliaryDirectory = Path.Combine(fixtureDirectory, "Auxiliary") + Path.DirectorySeparatorChar;

                foreach (string htmlFile in Directory.EnumerateFiles(fixtureDirectory, "*.html", SearchOption.AllDirectories).OrderBy(static path => path, StringComparer.Ordinal))
                {
                    if (htmlFile.StartsWith(auxiliaryDirectory, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string
                        pugFile = Path.ChangeExtension(htmlFile, ".pug"),
                        jsonFile = Path.ChangeExtension(htmlFile, ".json");

                    yield return new TestCaseData(pugFile, File.Exists(jsonFile) ? jsonFile : null, htmlFile).SetName
                    (
                        $"{nameof(CompileFile_ShouldRenderExpectedHtml)}({pugFile.Substring(fixtureDirectory.Length + 1).Replace(Path.DirectorySeparatorChar, '/')})"
                    );
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public static async Task CompileFile_ShouldRenderExpectedHtml(string pugFile, string? jsonFile, string htmlFile)
        {
            using MemoryStream output = new();

            if (jsonFile is null)
            {
                RenderDelegate template = new TemplateCompiler().CompileFile(pugFile);
                await template(output, RegisterFilters(new Options())).ConfigureAwait(false);
            }
            else
            {
                RenderDelegate<PugTestData> template = new TemplateCompiler().CompileFile<PugTestData>(pugFile);
                using StreamReader reader = File.OpenText(jsonFile);
                string json = await reader.ReadToEndAsync().ConfigureAwait(false);
                PugTestData data = JsonSerializer.Deserialize<PugTestData>
                (
                    json,
                    s_jsonSerializerOptions
                )!;

                await template(output, RegisterFilters(new Options<PugTestData>(data))).ConfigureAwait(false);
            }

            string
                actual = Encoding.UTF8.GetString(output.ToArray()).NormalizeLineEndings(),
                expected = ReadExpectedHtml(htmlFile);

            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
