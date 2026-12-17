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
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    internal enum DependencyKind
    {
        Entry,
        Include,
        NestedInclude,
        Layout,
        RawInclude
    }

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

        private static ImmutableArray<AdditionalText> CreateDependencyInputs(DependencyKind dependencyKind, out MemoryAdditionalText dependency)
        {
            MemoryAdditionalText other = Template("Other.pug", "p Independent");

            switch (dependencyKind)
            {
                case DependencyKind.Entry:
                    dependency = Template("Entry.pug", "p Before");
                    return [dependency, other];
                case DependencyKind.Include:
                    dependency = Template("Fragment.pug", "p Before");
                    return [Template("Entry.pug", "include Fragment.pug"), dependency, other];
                case DependencyKind.NestedInclude:
                    dependency = Template("Leaf.pug", "p Before");
                    return
                    [
                        Template("Entry.pug", "include Fragment.pug"),
                        Template("Fragment.pug", "include Leaf.pug"),
                        dependency,
                        other
                    ];
                case DependencyKind.Layout:
                    dependency = Template("Layout.pug", "main.Before\n  block content");
                    return [Template("Entry.pug", "extends Layout.pug\nblock content\n  p content"), dependency, other];
                case DependencyKind.RawInclude:
                    dependency = Template("Fragment.txt", "p Before");
                    return [Template("Entry.pug", "include Fragment.txt"), dependency, other];
                default:
                    throw new ArgumentOutOfRangeException(nameof(dependencyKind));
            }
        }
        #endregion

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

        [Test]
        public static void PugSourceGenerator_ReferencedFileEditShouldRegenerateOnlyDependentTemplate([Values] DependencyKind dependencyKind)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryAndOtherDeclarations);
            GeneratorDriver driver = Run(CreateTrackedDriver(CreateDependencyInputs(dependencyKind, out MemoryAdditionalText dependency)), compilation);
            TemplateGeneration
                original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New),
                other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);
            string catalog = GeneratedSources(driver)["Pug.Templates.Export.Page.g.cs"];
            MemoryAdditionalText changed = new(dependency.Path, dependencyKind is DependencyKind.Layout ? "main.After\n  block content" : "p After");

            driver = Run(driver.ReplaceAdditionalText(dependency, changed), compilation);
            Dictionary<string, string> sources = GeneratedSources(driver);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified), Is.Not.SameAs(original));
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                    Assert.That(sources[ImplementationName(original)], Does.Contain("After").And.Not.Contain("Before"));
                    Assert.That(sources["Pug.Templates.Export.Page.g.cs"], Is.EqualTo(catalog));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_SharedDependencyEditShouldRegenerateAllDependentsOnly()
        {
            CSharpCompilation compilation = CreateCompilation
            (
                c_entryAndOtherDeclarations + "\n[assembly: Pug.PugTemplate(\"Second.pug\", \"Second\")]"
            );
            MemoryAdditionalText shared = Template("Shared.pug", "p Before");
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        Template("Entry.pug", "include Shared.pug"),
                        Template("Second.pug", "include Shared.pug"),
                        Template("Other.pug", "p Independent"),
                        shared
                    ]
                ),
                compilation
            );
            TemplateGeneration other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);

            driver = Run(driver.ReplaceAdditionalText(shared, new MemoryAdditionalText(shared.Path, "p After")), compilation);
            Dictionary<string, string> sources = GeneratedSources(driver);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration
                        first = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified),
                        second = AssertLowering(driver, "Second.pug", IncrementalStepRunReason.Modified);

                    Assert.That(sources[ImplementationName(first)], Does.Contain("After").And.Not.Contain("Before"));
                    Assert.That(sources[ImplementationName(second)], Does.Contain("After").And.Not.Contain("Before"));
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                }
            );
        }

        [TestCase("A.pug", IncrementalStepRunReason.Cached)]
        [TestCase("B.pug", IncrementalStepRunReason.Modified)]
        public static void PugSourceGenerator_ChangedIncludeTargetShouldTrackOnlyCurrentDependency(string editedFile, IncrementalStepRunReason expectedReason)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            MemoryAdditionalText
                entry = Template("Entry.pug", "include A.pug"),
                first = Template("A.pug", "p First"),
                second = Template("B.pug", "p Second");
            GeneratorDriver driver = Run(CreateTrackedDriver([entry, first, second]), compilation);

            driver = Run(driver.ReplaceAdditionalText(entry, new MemoryAdditionalText(entry.Path, "include B.pug")), compilation);
            TemplateGeneration switched = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);

            Assert.That(GeneratedSources(driver)[ImplementationName(switched)], Does.Contain("Second").And.Not.Contain("First"));

            MemoryAdditionalText edited = editedFile is "A.pug" ? first : second;
            driver = Run(driver.ReplaceAdditionalText(edited, new MemoryAdditionalText(edited.Path, "p Changed")), compilation);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration current = AssertLowering(driver, "Entry.pug", expectedReason);
                    Assert.That(ReferenceEquals(current, switched), Is.EqualTo(expectedReason is IncrementalStepRunReason.Cached));
                    Assert.That(GeneratedSources(driver)[ImplementationName(current)], Does.Contain(editedFile is "A.pug" ? "Second" : "Changed"));
                }
            );
        }

        [TestCase(DependencyKind.Entry, false, "PUG902")]
        [TestCase(DependencyKind.Include, false, "PUG018")]
        [TestCase(DependencyKind.NestedInclude, false, "PUG018")]
        [TestCase(DependencyKind.Layout, false, "PUG017")]
        [TestCase(DependencyKind.Entry, true, "PUG902")]
        [TestCase(DependencyKind.Include, true, "PUG018")]
        [TestCase(DependencyKind.NestedInclude, true, "PUG018")]
        [TestCase(DependencyKind.Layout, true, "PUG017")]
        public static void PugSourceGenerator_UnavailableInputShouldRemoveOnlyAffectedSources(DependencyKind dependencyKind, bool unreadable, string expectedCode)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryAndOtherDeclarations);
            GeneratorDriver driver = Run(CreateTrackedDriver(CreateDependencyInputs(dependencyKind, out MemoryAdditionalText dependency)), compilation);
            TemplateGeneration other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);

            driver = unreadable
                ? driver.ReplaceAdditionalText(dependency, new MemoryAdditionalText(dependency.Path, null))
                : driver.RemoveAdditionalTexts([dependency]);
            driver = driver.RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified).IsLowered, Is.False);
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                    Assert.That(driver.GetRunResult().Diagnostics.Select(static diagnostic => diagnostic.Id), Is.EqualTo(new[] { expectedCode }));
                    Assert.That(GeneratedSources(driver).Keys, Is.EquivalentTo(new[] { ImplementationName(other), "Pug.Templates.Export.Other.g.cs", c_metadataName }));
                }
            );
        }

        [TestCase(DependencyKind.Entry, "PUG902")]
        [TestCase(DependencyKind.Include, "PUG018")]
        [TestCase(DependencyKind.Layout, "PUG017")]
        public static void PugSourceGenerator_DuplicateInputShouldDisableOnlyDependentsUntilRemoved(DependencyKind kind, string id)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryAndOtherDeclarations);
            ImmutableArray<AdditionalText> inputs = CreateDependencyInputs(kind, out MemoryAdditionalText dependency);
            MemoryAdditionalText duplicate = new(dependency.Path, "p Conflicting");
            GeneratorDriver original = Run
            (
                CreateTrackedDriver(inputs),
                compilation
            );

            GeneratorDriver ambiguous = original
                .AddAdditionalTexts([duplicate])
                .RunGenerators(compilation);

            Assert.That(ambiguous.GetRunResult().Diagnostics.Single().Id, Is.EqualTo(id));
            Assert.That
            (
                GeneratedSources(ambiguous).Keys,
                Does.Contain("Pug.Templates.Export.Other.g.cs").And.Not.Contain("Pug.Templates.Export.Page.g.cs")
            );

            GeneratorDriver restored = Run
            (
                ambiguous.RemoveAdditionalTexts([duplicate]),
                compilation
            );

            Assert.That(GeneratedSources(restored), Is.EqualTo(GeneratedSources(original)));
        }

        [Test]
        public static void PugSourceGenerator_RestoredInputShouldReplaceCachedFailureAndClearDiagnostic([Values(DependencyKind.Entry, DependencyKind.Include, DependencyKind.NestedInclude, DependencyKind.Layout)] DependencyKind dependencyKind, [Values] bool unreadable)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryAndOtherDeclarations);
            ImmutableArray<AdditionalText> files = CreateDependencyInputs(dependencyKind, out MemoryAdditionalText dependency);
            MemoryAdditionalText unavailable = new(dependency.Path, null);
            GeneratorDriver driver = CreateTrackedDriver(unreadable ? files.Replace(dependency, unavailable) : files.Remove(dependency)).RunGenerators(compilation);
            TemplateGeneration
                failed = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New),
                other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);

            Assert.That(failed.IsLowered, Is.False);
            Assert.That(driver.GetRunResult().Diagnostics, Has.Length.EqualTo(1));

            driver = unreadable ? driver.ReplaceAdditionalText(unavailable, dependency) : driver.AddAdditionalTexts([dependency]);
            driver = Run(driver, compilation);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration restored = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);
                    Assert.That(restored.IsLowered, Is.True);
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That
                    (
                        GeneratedSources(driver).Keys,
                        Is.EquivalentTo(new[] { ImplementationName(restored), ImplementationName(other), "Pug.Templates.Export.Page.g.cs", "Pug.Templates.Export.Other.g.cs", c_metadataName })
                    );
                }
            );
        }

        [TestCase("include Entry.pug", "PUG019", TestName = "PugSourceGenerator_CompositionFailureShouldRemoveSourcesAndRecover")]
        [TestCase("else\n  p orphan", "PUG014", TestName = "PugSourceGenerator_ParsingFailureShouldRemoveSourcesAndRecover")]
        [TestCase("br content", "PUG015", TestName = "PugSourceGenerator_LoweringFailureShouldRemoveSourcesAndRecover")]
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
