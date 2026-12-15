/********************************************************************************
* PugSourceGeneratorTests.Regeneration.Declarations.cs                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.SourceGeneration.Tests
{
    using Properties;

    internal sealed partial class PugSourceGeneratorTests
    {
        #region Private
        private static CSharpCompilation CreateModelCompilation(string properties, bool inherited = false) => CreateCompilation
        (
            "[assembly: Pug.PugTemplate(\"Entry.pug\", typeof(PageData), \"Page\")]\n" +
            c_otherDeclaration + "\n" +
            (inherited
                ? $"public class BaseData {{ {properties} }}\npublic sealed class PageData : BaseData {{ }}"
                : $"public sealed class PageData {{ {properties} }}")
        );

        private static GeneratorDriver RunModelTemplates(CSharpCompilation compilation, string entryTemplate) => Run
        (
            CreateTrackedDriver
            (
                [
                    new MemoryAdditionalText(VirtualPath("Entry.pug"), entryTemplate),
                    new MemoryAdditionalText(VirtualPath("Other.pug"), "p Independent")
                ]
            ),
            compilation
        );
        #endregion

        [Test]
        public static void PugSourceGenerator_RenamedExportShouldReuseImplementationAndReplaceCatalogMember()
        {
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver([new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content")]),
                CreateCompilation(c_entryDeclaration)
            );
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);
            string implementation = GeneratedSources(driver)[ImplementationName(original)];

            driver = Run(driver, CreateCompilation("[assembly: Pug.PugTemplate(\"Entry.pug\", \"Renamed\")]"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
                    Assert.That(GeneratedSources(driver)[ImplementationName(original)], Is.EqualTo(implementation));
                    Assert.That(GeneratedSources(driver).Keys, Is.EquivalentTo(new[] { ImplementationName(original), "Pug.Templates.Export.Renamed.g.cs", c_metadataName }));
                    Assert.That(GeneratedSources(driver)["Pug.Templates.Export.Renamed.g.cs"], Does.Contain("Renamed"));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_AddedAliasShouldReuseSingleImplementation()
        {
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver([new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content")]),
                CreateCompilation(c_entryDeclaration)
            );
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            driver = Run(driver, CreateCompilation(c_entryDeclaration + "\n[assembly: Pug.PugTemplate(\"Entry.pug\", \"Alias\")]"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
                    Assert.That
                    (
                        GeneratedSources(driver).Keys,
                        Is.EquivalentTo(new[] { ImplementationName(original), "Pug.Templates.Export.Page.g.cs", "Pug.Templates.Export.Alias.g.cs", c_metadataName })
                    );
                    Assert.That(GeneratedSources(driver)["Pug.Templates.Export.Alias.g.cs"], Does.Contain(original.Request!.GeneratedTypeName));
                }
            );
        }

        [TestCase("Page")]
        [TestCase("Alias")]
        public static void PugSourceGenerator_RemovedOneExportShouldRetainSharedImplementation(string remainingExport)
        {
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver([new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content")]),
                CreateCompilation(c_entryDeclaration + "\n[assembly: Pug.PugTemplate(\"Entry.pug\", \"Alias\")]")
            );
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            driver = Run(driver, CreateCompilation($"[assembly: Pug.PugTemplate(\"Entry.pug\", \"{remainingExport}\")]"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
                    Assert.That
                    (
                        GeneratedSources(driver).Keys,
                        Is.EquivalentTo(new[] { ImplementationName(original), $"Pug.Templates.Export.{remainingExport}.g.cs", c_metadataName })
                    );
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_RemovedLastExportShouldRemoveImplementationAndCatalog()
        {
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content"),
                        new MemoryAdditionalText(VirtualPath("Other.pug"), "p Independent")
                    ]
                ),
                CreateCompilation(c_otherDeclaration + "\n" + c_entryDeclaration)
            );
            TemplateGeneration other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);

            driver = Run(driver, CreateCompilation(c_otherDeclaration));

            Assert.Multiple
            (
                () =>
                {
                    AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Removed);
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                    Assert.That(GeneratedSources(driver).Keys, Is.EquivalentTo(new[] { ImplementationName(other), "Pug.Templates.Export.Other.g.cs", c_metadataName }));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_MovedDeclarationShouldRefreshCachedFailureLocation()
        {
            GeneratorDriver driver = CreateTrackedDriver([])
                .RunGenerators
                (
                    CreateCompilation(c_entryDeclaration)
                );
            TemplateGeneration failed = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);
            RoslynDiagnostic original = driver.GetRunResult().Diagnostics.Single();
            Assert.That(original.Id, Is.EqualTo("PUG902"));

            CSharpCompilation moved = CreateCompilation("\n\n" + c_entryDeclaration);
            driver = driver.RunGenerators(moved);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(failed));
                    RoslynDiagnostic current = AssertDiagnostic(driver.GetRunResult().Diagnostics.Single(), "PUG902", original.GetMessage(Resources.Culture));
                    Assert.That(current.Location.SourceTree, Is.SameAs(moved.SyntaxTrees.Single()));
                    Assert.That(current.Location.SourceSpan.Start, Is.EqualTo(original.Location.SourceSpan.Start + 2));
                    Assert.That(current.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(original.Location.GetLineSpan().StartLinePosition.Line + 2));
                    Assert.That(GeneratedSources(driver), Is.Empty);
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_ChangedEntryPathShouldReplaceOnlyAffectedImplementation()
        {
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver
                (
                    [
                        new MemoryAdditionalText(VirtualPath("Entry.pug"), "p Old"),
                        new MemoryAdditionalText(VirtualPath("Replacement.pug"), "p Replacement"),
                        new MemoryAdditionalText(VirtualPath("Other.pug"), "p Independent")
                    ]
                ),
                CreateCompilation(c_entryDeclaration + "\n" + c_otherDeclaration)
            );
            TemplateGeneration
                original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New),
                other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);

            driver = Run(driver, CreateCompilation("[assembly: Pug.PugTemplate(\"Replacement.pug\", \"Page\")]\n" + c_otherDeclaration));

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration replacement = AssertLowering(driver, "Replacement.pug", IncrementalStepRunReason.Modified);
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                    Assert.That(GeneratedSources(driver).Keys, Does.Not.Contain(ImplementationName(original)));
                    Assert.That(GeneratedSources(driver)[ImplementationName(replacement)], Does.Contain("Replacement").And.Not.Contain("Old"));
                    Assert.That(GeneratedSources(driver)["Pug.Templates.Export.Page.g.cs"], Does.Contain(replacement.Request!.GeneratedTypeName));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_ChangedDataTypeShouldReplaceImplementationAndCatalogSignature()
        {
            const string c_models = "\npublic sealed class FirstData { }\npublic sealed class SecondData { }";
            GeneratorDriver driver = Run
            (
                CreateTrackedDriver([new MemoryAdditionalText(VirtualPath("Entry.pug"), "p content")]),
                CreateCompilation("[assembly: Pug.PugTemplate(\"Entry.pug\", typeof(FirstData), \"Page\")]" + c_models)
            );
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            driver = Run(driver, CreateCompilation("[assembly: Pug.PugTemplate(\"Entry.pug\", typeof(SecondData), \"Page\")]" + c_models));

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration changed = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);
                    Assert.That(GeneratedSources(driver).Keys, Does.Not.Contain(ImplementationName(original)));
                    Assert.That(GeneratedSources(driver)[ImplementationName(changed)], Does.Contain("global::SecondData").And.Not.Contain("global::FirstData"));
                    Assert.That(GeneratedSources(driver)["Pug.Templates.Export.Page.g.cs"], Does.Contain("global::SecondData").And.Not.Contain("global::FirstData"));
                }
            );
        }

        [TestCase("public string Renamed { get; set; } = \"\";", "var Renamed =", "var Name =", false)]
        [TestCase("public string Name { get; set; } = \"\"; public int Count { get; set; }", "var Count =", null, false)]
        [TestCase("", null, "var Name =", false)]
        [TestCase("public string Renamed { get; set; } = \"\";", "var Renamed =", "var Name =", true)]
        [TestCase("public string Name { get; set; } = \"\"; public int Count { get; set; }", "var Count =", null, true)]
        [TestCase("", null, "var Name =", true)]
        public static void PugSourceGenerator_ChangedModelShapeShouldRegenerateOnlyItsTemplate(string properties, string? addedLocal, string? removedLocal, bool inherited)
        {
            GeneratorDriver driver = RunModelTemplates
            (
                CreateModelCompilation("public string Name { get; set; } = \"\";", inherited),
                "p content"
            );
            TemplateGeneration
                original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New),
                other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);
            string implementation = GeneratedSources(driver)[ImplementationName(original)];

            driver = Run(driver, CreateModelCompilation(properties, inherited));

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration changed = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);
                    string source = GeneratedSources(driver)[ImplementationName(changed)];

                    Assert.That(changed.GenerationKey, Is.Not.EqualTo(original.GenerationKey));
                    Assert.That(ImplementationName(changed), Is.EqualTo(ImplementationName(original)));
                    Assert.That(source, Is.Not.EqualTo(implementation));
                    if (addedLocal is not null)
                        Assert.That(source, Does.Contain(addedLocal));
                    if (removedLocal is not null)
                        Assert.That(source, Does.Not.Contain(removedLocal));
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void PugSourceGenerator_ChangedPropertyTypeShouldRetainInferredLocal(bool inherited)
        {
            GeneratorDriver driver = RunModelTemplates
            (
                CreateModelCompilation("public string Name { get; set; } = \"\";", inherited),
                "p= Name"
            );
            TemplateGeneration
                original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New),
                other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);
            string implementation = GeneratedSources(driver)[ImplementationName(original)];

            driver = Run
            (
                driver,
                CreateModelCompilation("public int Name { get; set; }", inherited)
            );

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration changed = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);
                    Assert.That(changed.GenerationKey, Is.Not.EqualTo(original.GenerationKey));
                    Assert.That(ImplementationName(changed), Is.EqualTo(ImplementationName(original)));
                    Assert.That(GeneratedSources(driver)[ImplementationName(changed)], Is.EqualTo(implementation).And.Contain("var Name ="));
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void PugSourceGenerator_UnchangedModelShapeShouldReuseLoweringAcrossCompilationChanges(bool editGetter)
        {
            CSharpCompilation compilation = CreateModelCompilation("public string Name => \"Before\";");
            GeneratorDriver driver = RunModelTemplates(compilation, "p= Name");
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);
            var sources = GeneratedSources(driver);
            CSharpCompilation updated = editGetter
                ? CreateModelCompilation("public string Name => \"After\";")
                : compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("internal sealed class Unrelated { }", path: VirtualPath("Unrelated.cs")));

            driver = Run(driver, updated);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.GetTypeByMetadataName("PageData"), Is.Not.SameAs(compilation.GetTypeByMetadataName("PageData")));
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
                    AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached);
                    Assert.That(GeneratedSources(driver).OrderBy(static pair => pair.Key), Is.EqualTo(sources.OrderBy(static pair => pair.Key)));
                }
            );
        }
    }
}
