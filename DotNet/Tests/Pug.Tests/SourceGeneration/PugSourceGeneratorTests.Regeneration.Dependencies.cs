/********************************************************************************
* PugSourceGeneratorTests.Regeneration.Dependencies.cs                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
    }
}
