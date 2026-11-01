/********************************************************************************
* PugSourceGeneratorTests.Regeneration.cs                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.SourceGeneration.Tests
{
    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        private const string
            c_entryDeclaration = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]",
            c_otherDeclaration = "[assembly: Pug.PugTemplate(\"Other.pug\", \"Other\")]";

        private static CSharpGeneratorDriver CreateTrackedDriver(ImmutableArray<AdditionalText> files, string? prefix = null) => CreateDriver
        (
            new PugSourceGenerator(),
            files,
            CreateAnalyzerConfigOptions(s_projectDirectory, prefix),
            trackIncrementalGeneratorSteps: true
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

        private static string ImplementationName(TemplateGeneration generation) => $"{generation.Request!.GeneratedTypeName}.g.cs";

        private static ImmutableArray<AdditionalText> CreateDependencyInputs(string dependencyKind, out MemoryAdditionalText dependency)
        {
            MemoryAdditionalText other = new(VirtualPath("Other.pug"), "p Independent");

            switch (dependencyKind)
            {
                case "entry":
                    dependency = new(VirtualPath("Entry.pug"), "p Before");
                    return [dependency, other];
                case "include":
                    dependency = new(VirtualPath("Fragment.pug"), "p Before");
                    return [new MemoryAdditionalText(VirtualPath("Entry.pug"), "include Fragment.pug"), dependency, other];
                case "raw include":
                    dependency = new(VirtualPath("Fragment.txt"), "p Before");
                    return [new MemoryAdditionalText(VirtualPath("Entry.pug"), "include Fragment.txt"), dependency, other];
                case "nested include":
                    dependency = new(VirtualPath("Leaf.pug"), "p Before");
                    return
                    [
                        new MemoryAdditionalText(VirtualPath("Entry.pug"), "include Fragment.pug"),
                        new MemoryAdditionalText(VirtualPath("Fragment.pug"), "include Leaf.pug"),
                        dependency,
                        other
                    ];
                default:
                    dependency = new(VirtualPath("Layout.pug"), "main.Before\n  block content");
                    return [new MemoryAdditionalText(VirtualPath("Entry.pug"), "extends Layout.pug\nblock content\n  p content"), dependency, other];
            }
        }
        #endregion

        [Test]
        public static void PugSourceGenerator_OutputShouldBeDeterministicAcrossAdditionalFileOrder()
        {
            const string c_declaration = "[assembly: Pug.PugTemplate(\"Entry.pug\", \"Page\")]";

            MemoryAdditionalText
                entry = new(VirtualPath("Entry.pug"), "include Fragment.pug"),
                fragment = new(VirtualPath("Fragment.pug"), "p Stable");

            CSharpCompilation compilation = CreateCompilation(c_declaration);

            GeneratorDriver
                first = Run(CreatePugDriver(entry, fragment), compilation),
                second = Run(CreatePugDriver(fragment, entry), compilation);

            Assert.That
            (
                GeneratedSources(first).OrderBy(static pair => pair.Key),
                Is.EqualTo(GeneratedSources(second).OrderBy(static pair => pair.Key))
            );
        }

        [TestCase("p content", false)]
        [TestCase("p content", true)]
        [TestCase("include Missing.pug", false)]
        [TestCase("include Missing.pug", true)]
        [TestCase("else\n  p orphan", false)]
        [TestCase("else\n  p orphan", true)]
        [TestCase("br content", false)]
        [TestCase("br content", true)]
        public static void PugSourceGenerator_UnchangedInputsShouldReuseSuccessfulOrFailedLowering(string content, bool replaceFile)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            MemoryAdditionalText entry = new(VirtualPath("Entry.pug"), content);
            GeneratorDriver driver = CreateTrackedDriver([entry]).RunGenerators(compilation);
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);
            GeneratorDriverRunResult first = driver.GetRunResult();
            Dictionary<string, string> sources = GeneratedSources(driver);

            if (replaceFile)
                driver = driver.ReplaceAdditionalText(entry, new MemoryAdditionalText(entry.Path, content));

            driver = driver.RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(original.IsLowered, Is.EqualTo(content is "p content"));
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
                    Assert.That(GeneratedSources(driver).OrderBy(static pair => pair.Key), Is.EqualTo(sources.OrderBy(static pair => pair.Key)));
                    Assert.That(driver.GetRunResult().Diagnostics, Is.EqualTo(first.Diagnostics));
                }
            );
        }

        [TestCase("add", false)]
        [TestCase("edit", false)]
        [TestCase("remove", false)]
        [TestCase("reorder", false)]
        [TestCase("add", true)]
        [TestCase("edit", true)]
        [TestCase("remove", true)]
        [TestCase("reorder", true)]
        public static void PugSourceGenerator_UnrelatedFileChangesShouldReuseLowering(string change, bool invalidTemplate)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration);
            MemoryAdditionalText
                entry = new(VirtualPath("Entry.pug"), invalidTemplate ? "else\n  p orphan" : "p content"),
                unused = new(VirtualPath("Unused.pug"), "p Unused");
            GeneratorDriver driver = CreateTrackedDriver([entry, unused]).RunGenerators(compilation);
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);
            Dictionary<string, string> sources = GeneratedSources(driver);
            ImmutableArray<RoslynDiagnostic> diagnostics = driver.GetRunResult().Diagnostics;

            driver = change switch
            {
                "add" => driver.AddAdditionalTexts([new MemoryAdditionalText(VirtualPath("Added.pug"), "p Added")]),
                "edit" => driver.ReplaceAdditionalText(unused, new MemoryAdditionalText(unused.Path, "p Changed")),
                "remove" => driver.RemoveAdditionalTexts([unused]),
                _ => driver.ReplaceAdditionalTexts([unused, entry])
            };
            driver = driver.RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(original.IsLowered, Is.EqualTo(!invalidTemplate));
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
                    Assert.That(GeneratedSources(driver).OrderBy(static pair => pair.Key), Is.EqualTo(sources.OrderBy(static pair => pair.Key)));
                    Assert.That(driver.GetRunResult().Diagnostics, Is.EqualTo(diagnostics));
                }
            );
        }

        [TestCase("entry")]
        [TestCase("include")]
        [TestCase("nested include")]
        [TestCase("layout")]
        [TestCase("raw include")]
        public static void PugSourceGenerator_ReferencedFileEditShouldRegenerateOnlyDependentTemplate(string dependencyKind)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration);
            GeneratorDriver driver = Run(CreateTrackedDriver(CreateDependencyInputs(dependencyKind, out MemoryAdditionalText dependency)), compilation);
            TemplateGeneration
                original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New),
                other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);
            string catalog = GeneratedSources(driver)["Pug.Templates.Export.Page.g.cs"];
            MemoryAdditionalText changed = new(dependency.Path, dependencyKind is "layout" ? "main.After\n  block content" : "p After");

            driver = Run(driver.ReplaceAdditionalText(dependency, changed), compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified), Is.Not.SameAs(original));
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                    Assert.That(GeneratedSources(driver)[ImplementationName(original)], Does.Contain("After").And.Not.Contain("Before"));
                    Assert.That(GeneratedSources(driver)["Pug.Templates.Export.Page.g.cs"], Is.EqualTo(catalog));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_SharedDependencyEditShouldRegenerateAllDependentsOnly()
        {
            CSharpCompilation compilation = CreateCompilation
            (
                c_entryDeclaration + "\n" + c_otherDeclaration + "\n[assembly: Pug.PugTemplate(\"Second.pug\", \"Second\")]"
            );
            MemoryAdditionalText shared = new(VirtualPath("Shared.pug"), "p Before");
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        new MemoryAdditionalText(VirtualPath("Entry.pug"), "include Shared.pug"),
                        new MemoryAdditionalText(VirtualPath("Second.pug"), "include Shared.pug"),
                        new MemoryAdditionalText(VirtualPath("Other.pug"), "p Independent"),
                        shared
                    ]
                ),
                compilation
            );
            TemplateGeneration other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);

            driver = Run(driver.ReplaceAdditionalText(shared, new MemoryAdditionalText(shared.Path, "p After")), compilation);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration
                        first = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified),
                        second = AssertLowering(driver, "Second.pug", IncrementalStepRunReason.Modified);

                    Assert.That(GeneratedSources(driver)[ImplementationName(first)], Does.Contain("After").And.Not.Contain("Before"));
                    Assert.That(GeneratedSources(driver)[ImplementationName(second)], Does.Contain("After").And.Not.Contain("Before"));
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
                entry = new(VirtualPath("Entry.pug"), "include A.pug"),
                first = new(VirtualPath("A.pug"), "p First"),
                second = new(VirtualPath("B.pug"), "p Second");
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

        [TestCase("entry", false, "PUG902")]
        [TestCase("include", false, "PUG018")]
        [TestCase("nested include", false, "PUG018")]
        [TestCase("layout", false, "PUG017")]
        [TestCase("entry", true, "PUG902")]
        [TestCase("include", true, "PUG018")]
        [TestCase("nested include", true, "PUG018")]
        [TestCase("layout", true, "PUG017")]
        public static void PugSourceGenerator_UnavailableInputShouldRemoveOnlyAffectedSources(string dependencyKind, bool unreadable, string expectedCode)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration);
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

        [TestCase("entry", false)]
        [TestCase("include", false)]
        [TestCase("nested include", false)]
        [TestCase("layout", false)]
        [TestCase("entry", true)]
        [TestCase("include", true)]
        [TestCase("nested include", true)]
        [TestCase("layout", true)]
        public static void PugSourceGenerator_RestoredInputShouldReplaceCachedFailureAndClearDiagnostic(string dependencyKind, bool unreadable)
        {
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration);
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
            CSharpCompilation compilation = CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration);
            MemoryAdditionalText
                entry = new(VirtualPath("Entry.pug"), "p Original"),
                invalid = new(entry.Path, invalidContent);
            GeneratorDriver driver = Run(CreateTrackedDriver([entry, new MemoryAdditionalText(VirtualPath("Other.pug"), "p Independent")]), compilation);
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

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration repaired = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);
                    Assert.That(GeneratedSources(driver)[ImplementationName(repaired)], Does.Contain("Repaired").And.Not.Contain("Original"));
                    Assert.That(GeneratedSources(driver).Keys, Does.Contain("Pug.Templates.Export.Page.g.cs"));
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                }
            );
        }
    }
}
