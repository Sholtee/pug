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
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    using Compilation;
    using TestUtilities;

    [TestFixture]
    internal sealed class PugTests
    {
        private const string c_fixtureDirectory = "Pug";

        private static string ReadExpectedHtml(string htmlFile) => File.ReadAllText(htmlFile).NormalizeLineEndings().TrimEnd('\n');

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                string fixtureDirectory = Path.Combine(Environment.CurrentDirectory, c_fixtureDirectory, "PugFiles");

                foreach (string htmlFile in Directory.EnumerateFiles(fixtureDirectory, "*.html", SearchOption.AllDirectories).OrderBy(static path => path, StringComparer.Ordinal))
                {
                    string
                        pugFile = Path.ChangeExtension(htmlFile, ".pug"),
                        relativePath = pugFile.Substring(fixtureDirectory.Length + 1).Replace(Path.DirectorySeparatorChar, '/');

                    yield return new TestCaseData(pugFile, htmlFile).SetName($"{nameof(CompileFile_ShouldRenderExpectedHtml)}({relativePath})");
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public static async Task CompileFile_ShouldRenderExpectedHtml(string pugFile, string htmlFile)
        {
            RenderDelegate template = new TemplateCompiler().CompileFile(pugFile);

            using MemoryStream output = new();
            await template(output, new Options()).ConfigureAwait(false);

            string
                actual = Encoding.UTF8.GetString(output.ToArray()).NormalizeLineEndings(),
                expected = ReadExpectedHtml(htmlFile);

            Assert.That(actual, Is.EqualTo(expected));
        }
    }
}
