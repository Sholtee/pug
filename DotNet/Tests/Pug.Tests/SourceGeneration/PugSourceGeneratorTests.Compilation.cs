/********************************************************************************
* PugSourceGeneratorTests.Compilation.cs                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Pug.Tests;

    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        private static readonly string
            s_pugDirectory = Path.Combine(Environment.CurrentDirectory, "Pug"),
            s_fixtureDirectory = Path.Combine(s_pugDirectory, "PugFiles"),
            s_auxiliaryDirectory = Path.Combine(s_fixtureDirectory, "Auxiliary") + Path.DirectorySeparatorChar;

        private static readonly ImmutableArray<AdditionalText> s_additionalFiles = LoadAdditionalFiles();

        /// <summary>Loads the rendering templates and their dependencies once, excluding diagnostic fixtures.</summary>
        private static ImmutableArray<AdditionalText> LoadAdditionalFiles()
        {
            string invalidDirectory = Path.Combine(s_auxiliaryDirectory, "Invalid") + Path.DirectorySeparatorChar;

            return
            [
                ..Directory
                    .EnumerateFiles(s_fixtureDirectory, "*", SearchOption.AllDirectories)
                    .Where
                    (
                        path => path.StartsWith(s_auxiliaryDirectory, StringComparison.OrdinalIgnoreCase)
                            ? !path.StartsWith(invalidDirectory, StringComparison.OrdinalIgnoreCase)
                            : Path.GetExtension(path) is ".pug"
                    )
                    .Select(ReadFile)
            ];
        }
        #endregion

        public static IEnumerable<TestCaseData> CompilationCases
        {
            get
            {
                IEnumerable<string> templates = Directory
                    .EnumerateFiles(s_fixtureDirectory, "*.pug", SearchOption.AllDirectories)
                    .OrderBy(static path => path, StringComparer.Ordinal);

                foreach (string pugFile in templates)
                {
                    if (pugFile.StartsWith(s_auxiliaryDirectory, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string
                        jsonFile = Path.ChangeExtension(pugFile, ".json"),
                        caseName = pugFile
                            .Substring(s_fixtureDirectory.Length + 1)
                            .Replace(Path.DirectorySeparatorChar, '/');

                    Type? modelType = null;
                    if (File.Exists(jsonFile))
                        modelType = caseName.StartsWith("Dynamic/", StringComparison.OrdinalIgnoreCase) ? typeof(JsonModel) : typeof(PugTestData);

                    yield return new TestCaseData(pugFile, modelType)
                        .SetName($"{nameof(PugSourceGenerator_ShouldCompilePugTestsCase)}({caseName})");
                }
            }
        }

        [TestCaseSource(nameof(CompilationCases))]
        public static void PugSourceGenerator_ShouldCompilePugTestsCase(string pugFile, Type? modelType)
        {
            string templatePath = pugFile
                .Substring(s_pugDirectory.Length + 1)
                .Replace(Path.DirectorySeparatorChar, '/');

            using MemoryStream output = new();
            Emit
            (
                CreatePugDriver(s_additionalFiles),
                CreateCompilation
                (
                    DeclarePage(templatePath, modelType),
                    path: "Pug/GeneratorTests.cs"
                ),
                output
            );
        }

        [Test]
        public static void PugSourceGenerator_OutputShouldBeDeterministicAcrossAdditionalFileOrder()
        {
            MemoryAdditionalText
                entry = Template("Entry.pug", "include Fragment.pug"),
                fragment = Template("Fragment.pug", "p Stable");

            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);

            GeneratorDriver
                first = Run(CreatePugDriver(entry, fragment), compilation),
                second = Run(CreatePugDriver(fragment, entry), compilation);

            Assert.That(GeneratedSources(first), Is.EqualTo(GeneratedSources(second)));
        }

        [Test]
        public static void PugSourceGenerator_WithoutDeclarationsShouldSkipReadingAdditionalFiles()
        {
            Mock<AdditionalText> file = new(MockBehavior.Strict);
            file
                .SetupGet(static input => input.Path)
                .Returns("Unrelated.txt");

            GeneratorDriver driver = Run
            (
                CreatePugDriver(file.Object),
                CreateCompilation(string.Empty)
            );

            Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
            file.Verify(static input => input.GetText(It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
