/********************************************************************************
* PugSourceGeneratorTests.Regeneration.Options.cs                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        private static GeneratorDriver UpdateGeneratorOptions(GeneratorDriver driver, string projectDirectory, string? prefix = null) => driver.WithUpdatedAnalyzerConfigOptions
        (
            CreateAnalyzerConfigOptionsProvider(CreateAnalyzerConfigOptions(projectDirectory, prefix))
        );
        #endregion

        [Test]
        public static void PugSourceGenerator_ChangedPrefixShouldRegenerateAllImplementations()
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration);
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content"),
                        new MemoryAdditionalText(VirtualPath("Other.pug"), "p Other")
                    ]
                ),
                compilation
            );
            Dictionary<string, string> original = GeneratedSources(driver);

            driver = Run(UpdateGeneratorOptions(driver, s_projectDirectory, "_changed_"), compilation);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration
                        entry = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified),
                        other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Modified);
                    var sources = GeneratedSources(driver);
                    Assert.That(sources.Keys, Is.EquivalentTo(original.Keys));
                    Assert.That(sources[ImplementationName(entry)], Does.Contain("_changed_").And.Not.Contain(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
                    Assert.That(sources[ImplementationName(other)], Does.Contain("_changed_").And.Not.Contain(CodeGenerationOptions.DefaultInternalVariableNamePrefix));
                    Assert.That(sources["Pug.Templates.Export.Page.g.cs"], Is.EqualTo(original["Pug.Templates.Export.Page.g.cs"]));
                    Assert.That(sources["Pug.Templates.Export.Other.g.cs"], Is.EqualTo(original["Pug.Templates.Export.Other.g.cs"]));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_EquivalentOptionsShouldReuseLowering()
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            GeneratorDriver driver = Run(CreateTrackedDriver([new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content")], "_custom_"), compilation);
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            driver = Run(UpdateGeneratorOptions(driver, s_projectDirectory, "_custom_"), compilation);

            Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
        }

        [Test]
        public static void PugSourceGenerator_InvalidConfigurationShouldRemoveSourcesAndRecoverWhenCorrected()
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            GeneratorDriver driver = Run(CreateTrackedDriver([new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content")]), compilation);

            driver = UpdateGeneratorOptions(driver, s_projectDirectory, "invalid-prefix").RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics.Single().Id, Is.EqualTo("PUG903"));
                    Assert.That(GeneratedSources(driver), Is.Empty);
                    AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Removed);
                }
            );

            driver = Run(UpdateGeneratorOptions(driver, s_projectDirectory, "_fixed_"), compilation);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration restored = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);
                    Assert.That(GeneratedSources(driver).Keys, Is.EquivalentTo(new[] { ImplementationName(restored), "Pug.Templates.Export.Page.g.cs", c_metadataName }));
                    Assert.That(GeneratedSources(driver)[ImplementationName(restored)], Does.Contain("_fixed_"));
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_ChangedProjectDirectoryShouldRefreshLogicalTemplatePath()
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            GeneratorDriver driver = Run(CreateTrackedDriver([new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content")]), compilation);
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            driver = Run(UpdateGeneratorOptions(driver, Path.GetDirectoryName(VirtualPath("Entry.pug"))!), compilation);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration changed = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);
                    Assert.That(changed.Request!.TemplatePath, Is.EqualTo("Entry.pug"));
                    Assert.That(changed.Request.TemplatePath, Is.Not.EqualTo(original.Request!.TemplatePath));
                    Assert.That(GeneratedSources(driver).Keys, Does.Not.Contain(ImplementationName(original)));
                    Assert.That(GeneratedSources(driver).Keys, Is.EquivalentTo(new[] { ImplementationName(changed), "Pug.Templates.Export.Page.g.cs", c_metadataName }));
                }
            );
        }
    }
}
