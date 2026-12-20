/********************************************************************************
* PugSourceGeneratorTests.Regeneration.cs                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
        private static CSharpGeneratorDriver CreateTrackedDriver(ImmutableArray<AdditionalText> files, string? prefix = null) => CreateDriver
        (
            new PugSourceGenerator(),
            files,
            CreateAnalyzerConfigOptions(s_projectDirectory, prefix),
            trackIncrementalGeneratorSteps: true
        );

        private static GeneratorDriver RunEntryTemplate(CSharpCompilation compilation, string? prefix = null) => Run
        (
            CreateTrackedDriver
            (
                [
                    Template("Entry.pug", "p content")
                ],
                prefix
            ),
            compilation
        );

        private static TemplateGeneration AssertLowering(GeneratorDriver driver, string fileName, IncrementalStepRunReason expectedReason)
        {
            (object value, IncrementalStepRunReason reason) = driver
                .GetRunResult()
                .Results.Single()
                .TrackedSteps["TemplateLowering"]
                .SelectMany(static step => step.Outputs)
                .Single(output => Path.GetFileName(((TemplateGeneration) output.Value).Request!.TemplatePath) == fileName);

            Assert.That(reason, Is.EqualTo(expectedReason), $"Lowering {fileName}");
            return (TemplateGeneration) value;
        }

        /// <summary>Checks that a second run reuses the lowered template and preserves all output and diagnostics.</summary>
        private static void AssertGenerationUnchanged(GeneratorDriver original, GeneratorDriver updated, bool expectedLowered)
        {
            TemplateGeneration generation = AssertLowering(original, "Entry.pug", IncrementalStepRunReason.New);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.IsLowered, Is.EqualTo(expectedLowered));
                    Assert.That(AssertLowering(updated, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(generation));
                    Assert.That(GeneratedSources(updated), Is.EqualTo(GeneratedSources(original)));
                    Assert.That(updated.GetRunResult().Diagnostics, Is.EqualTo(original.GetRunResult().Diagnostics));
                }
            );
        }

        private static string ImplementationName(TemplateGeneration generation) => $"{generation.Request!.GeneratedTypeName}.g.cs";
        #endregion

        [Test]
        public static void PugSourceGenerator_UnchangedInputsShouldReuseSuccessfulOrFailedLowering([Values("p content", "include Missing.pug", "else\n  p orphan", "br content")] string content, [Values] bool replaceFile)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            MemoryAdditionalText entry = Template("Entry.pug", content);
            GeneratorDriver
                original = CreateTrackedDriver([entry])
                    .RunGenerators(compilation),
                updated = replaceFile
                    ? original.ReplaceAdditionalText
                    (
                        entry,
                        new MemoryAdditionalText(entry.Path, content)
                    )
                    : original;

            AssertGenerationUnchanged
            (
                original,
                updated.RunGenerators(compilation),
                expectedLowered: content is "p content"
            );
        }

        [Test]
        public static void PugSourceGenerator_UnrelatedFileChangesShouldReuseLowering([Values("add", "edit", "remove", "reorder")] string change, [Values] bool invalidTemplate)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            MemoryAdditionalText
                entry = Template("Entry.pug", invalidTemplate ? "else\n  p orphan" : "p content"),
                unused = Template("Unused.pug", "p Unused");
            GeneratorDriver original = CreateTrackedDriver([entry, unused])
                .RunGenerators(compilation);

            GeneratorDriver updated = change switch
            {
                "add" => original.AddAdditionalTexts
                (
                    [
                        Template("Added.pug", "p Added")
                    ]
                ),
                "edit" => original.ReplaceAdditionalText
                (
                    unused,
                    new MemoryAdditionalText(unused.Path, "p Changed")
                ),
                "remove" => original.RemoveAdditionalTexts([unused]),
                "reorder" => original.ReplaceAdditionalTexts([unused, entry]),
                _ => throw new ArgumentOutOfRangeException(nameof(change))
            };

            AssertGenerationUnchanged
            (
                original,
                updated.RunGenerators(compilation),
                expectedLowered: !invalidTemplate
            );
        }

        [TestCase("include Entry.pug", "PUG019", TestName = "PugSourceGenerator_CompositionFailureShouldRemoveSourcesAndRecover")]
        [TestCase("else\n  p orphan", "PUG014", TestName = "PugSourceGenerator_ParsingFailureShouldRemoveSourcesAndRecover")]
        [TestCase("br content", "PUG015", TestName = "PugSourceGenerator_LoweringFailureShouldRemoveSourcesAndRecover")]
        [TestCase("mixin item()\n  div\n    - return\n+item()", "PUG024", TestName = "PugSourceGenerator_EscapingJumpShouldRemoveSourcesAndRecover")]
        public static void PugSourceGenerator_InvalidContentShouldRemoveSourcesAndRecover(string invalidContent, string expectedCode)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryAndOtherDeclarations);
            MemoryAdditionalText
                entry = Template("Entry.pug", "p Original"),
                invalid = new(entry.Path, invalidContent);
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        entry,
                        Template("Other.pug", "p Independent")
                    ]
                ),
                compilation
            );
            TemplateGeneration other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);

            driver = driver.ReplaceAdditionalText(entry, invalid).RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified).IsLowered, Is.False);
                    Assert.That(driver.GetRunResult().Diagnostics.Single().Id, Is.EqualTo(expectedCode));
                    Assert.That(GeneratedSources(driver).Keys, Is.EquivalentTo(new[] { ImplementationName(other), "Pug.Templates.Export.Other.g.cs", c_metadataName }));
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                }
            );

            driver = Run(driver.ReplaceAdditionalText(invalid, new MemoryAdditionalText(entry.Path, "p Repaired")), compilation);
            Dictionary<string, string> sources = GeneratedSources(driver);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration repaired = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);
                    Assert.That(sources[ImplementationName(repaired)], Does.Contain("Repaired").And.Not.Contain("Original"));
                    Assert.That(sources.Keys, Does.Contain("Pug.Templates.Export.Page.g.cs"));
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                }
            );
        }
    }
}
