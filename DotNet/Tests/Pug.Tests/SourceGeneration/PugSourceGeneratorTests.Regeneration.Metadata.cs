/********************************************************************************
* PugSourceGeneratorTests.Regeneration.Metadata.cs                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        private const string c_metadataName = "Pug.Templates.Metadata.g.cs";

        private static IncrementalStepRunReason MetadataOutputReason(GeneratorDriver driver) => driver
            .GetRunResult()
            .Results.Single()
            .TrackedOutputSteps.Values
            .SelectMany(static steps => steps)
            .Single(static step => step.Inputs.Any(static input => input.Source.Name is "CatalogMetadata"))
            .Outputs.Single().Reason;
        #endregion

        [TestCase("_custom_")]
        [TestCase("_changed_")]
        public static void PugSourceGenerator_UpdatedOptionsShouldReuseMetadata(string prefix)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            GeneratorDriver driver = RunEntryTemplate(compilation, "_custom_");
            string metadata = GeneratedSources(driver)[c_metadataName];

            driver = Run(UpdateGeneratorOptions(driver, s_projectDirectory, prefix), compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(MetadataOutputReason(driver), Is.EqualTo(IncrementalStepRunReason.Cached));
                    Assert.That(GeneratedSources(driver)[c_metadataName], Is.EqualTo(metadata));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_FirstSuccessfulTemplateShouldEmitMetadata()
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            GeneratorDriver driver = CreateTrackedDriver([]).RunGenerators(compilation);
            Assert.That(GeneratedSources(driver), Is.Empty);

            driver = Run
            (
                driver.AddAdditionalTexts
                (
                    [
                        Template("Entry.pug", "p content")
                    ]
                ),
                compilation
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(GeneratedSources(driver).Keys, Does.Contain(c_metadataName));
                    Assert.That(MetadataOutputReason(driver), Is.EqualTo(IncrementalStepRunReason.Modified));
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                }
            );
        }

        [TestCase("edit")]
        [TestCase("add")]
        [TestCase("remove")]
        public static void PugSourceGenerator_RemainingSuccessfulTemplatesShouldReuseMetadata(string change)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryAndOtherDeclarations);
            MemoryAdditionalText entry = Template("Entry.pug", "p content");
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        entry,
                        Template("Other.pug", "p Other")
                    ]
                ),
                compilation
            );
            string metadata = GeneratedSources(driver)[c_metadataName];

            switch (change)
            {
                case "edit":
                    driver = driver.ReplaceAdditionalText(entry, new MemoryAdditionalText(entry.Path, "p Changed"));
                    break;
                case "add":
                    driver = driver.AddAdditionalTexts
                    (
                        [
                            Template("Added.pug", "p Added")
                        ]
                    );
                    compilation = CreateCompilation(c_entryAndOtherDeclarations + "\n[assembly: Pug.PugTemplate(\"Added.pug\", \"Added\")]");
                    break;
                default:
                    compilation = CreateCompilation(c_entryDeclaration);
                    break;
            }
            driver = Run(driver, compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(MetadataOutputReason(driver), Is.EqualTo(IncrementalStepRunReason.Cached));
                    Assert.That(GeneratedSources(driver)[c_metadataName], Is.EqualTo(metadata));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_LastSuccessfulTemplateRemovedOrFailedShouldRemoveMetadata([Values] bool failTemplate)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            MemoryAdditionalText entry = Template("Entry.pug", "p content");
            GeneratorDriver driver = Run(CreateTrackedDriver([entry]), compilation);
            Assert.That(GeneratedSources(driver).Keys, Does.Contain(c_metadataName));

            driver = failTemplate
                ? driver.ReplaceAdditionalText(entry, new MemoryAdditionalText(entry.Path, "else\n  p orphan")).RunGenerators(compilation)
                : Run(driver, CreateCompilation(string.Empty));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(GeneratedSources(driver), Is.Empty);
                    Assert.That(MetadataOutputReason(driver), Is.EqualTo(IncrementalStepRunReason.Modified));
                    Assert.That(driver.GetRunResult().Diagnostics.Length, Is.EqualTo(failTemplate ? 1 : 0));
                }
            );
        }
    }
}
