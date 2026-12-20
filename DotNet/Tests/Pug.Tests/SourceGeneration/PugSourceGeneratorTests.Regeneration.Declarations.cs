/********************************************************************************
* PugSourceGeneratorTests.Regeneration.Declarations.cs                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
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
        [Test]
        public static void PugSourceGenerator_RenamedExportShouldReuseImplementationAndReplaceCatalogMember()
        {
            GeneratorDriver driver = RunEntryTemplate
            (
                CreateCompilation(c_entryDeclaration)
            );
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);
            string implementation = GeneratedSources(driver)[ImplementationName(original)];

            driver = Run(driver, CreateCompilation("[assembly: Pug.PugTemplate(\"Entry.pug\", \"Renamed\")]"));
            Dictionary<string, string> sources = GeneratedSources(driver);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
                    Assert.That(sources[ImplementationName(original)], Is.EqualTo(implementation));
                    Assert.That(sources.Keys, Is.EquivalentTo(new[] { ImplementationName(original), "Pug.Templates.Export.Renamed.g.cs", c_metadataName }));
                    Assert.That(sources["Pug.Templates.Export.Renamed.g.cs"], Does.Contain("Renamed"));
                }
            );
        }

        [Test]
        public static void PugSourceGenerator_AddedAliasShouldReuseSingleImplementation()
        {
            GeneratorDriver driver = RunEntryTemplate
            (
                CreateCompilation(c_entryDeclaration)
            );
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            driver = Run(driver, CreateCompilation(c_entryDeclaration + "\n[assembly: Pug.PugTemplate(\"Entry.pug\", \"Alias\")]"));
            Dictionary<string, string> sources = GeneratedSources(driver);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(original));
                    Assert.That
                    (
                        sources.Keys,
                        Is.EquivalentTo(new[] { ImplementationName(original), "Pug.Templates.Export.Page.g.cs", "Pug.Templates.Export.Alias.g.cs", c_metadataName })
                    );
                    Assert.That(sources["Pug.Templates.Export.Alias.g.cs"], Does.Contain(original.Request!.GeneratedTypeName));
                }
            );
        }

        [TestCase("Page")]
        [TestCase("Alias")]
        public static void PugSourceGenerator_RemovedOneExportShouldRetainSharedImplementation(string remainingExport)
        {
            GeneratorDriver driver = RunEntryTemplate
            (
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
                        Template("Entry.pug", "p content"),
                        Template("Other.pug", "p Independent")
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

        [TestCase("bad-name", "PUG901")]
        [TestCase("Other", "PUG904")]
        public static void PugSourceGenerator_ReplacedTreeShouldRetainValidExportsAndRefreshErrorLocation(string member, string id)
        {
            string source = c_otherDeclaration + $"\n[assembly: Pug.PugTemplate(\"Entry.pug\", \"{member}\")]";
            GeneratorDriver original = CreateTrackedDriver
            (
                [Template("Other.pug", "p Valid")]
            )
            .RunGenerators
            (
                CreateCompilation(source)
            );

            CSharpCompilation edited = CreateCompilation(source + "\n// Edit below both declarations");
            GeneratorDriver updated = original.RunGenerators(edited);
            RoslynDiagnostic diagnostic = updated.GetRunResult().Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Id, Is.EqualTo(id));
                    Assert.That(diagnostic.Location.SourceTree, Is.SameAs(edited.SyntaxTrees.Single()));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(1));
                    Assert.That(GeneratedSources(updated).Keys, Does.Contain("Pug.Templates.Export.Other.g.cs"));
                }
            );
        }

        [TestCase("\n\n" + c_entryDeclaration, 2)]
        [TestCase(c_entryDeclaration + "\n// Edit below the attribute", 0)]
        public static void PugSourceGenerator_ReplacedTreeShouldRefreshCachedFailureLocation(string source, int offset)
        {
            GeneratorDriver driver = CreateTrackedDriver([])
                .RunGenerators
                (
                    CreateCompilation(c_entryDeclaration)
                );
            TemplateGeneration failed = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);
            RoslynDiagnostic original = driver.GetRunResult().Diagnostics.Single();
            Assert.That(original.Id, Is.EqualTo("PUG902"));

            CSharpCompilation updated = CreateCompilation(source);
            driver = driver.RunGenerators(updated);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Cached), Is.SameAs(failed));
                    RoslynDiagnostic current = AssertDiagnostic(driver.GetRunResult().Diagnostics.Single(), "PUG902", original.GetMessage(Resources.Culture));
                    Assert.That(current.Location.SourceTree, Is.SameAs(updated.SyntaxTrees.Single()));
                    Assert.That(current.Location.SourceSpan.Start, Is.EqualTo(original.Location.SourceSpan.Start + offset));
                    Assert.That(current.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(original.Location.GetLineSpan().StartLinePosition.Line + offset));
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
                        Template("Entry.pug", "p Old"),
                        Template("Replacement.pug", "p Replacement"),
                        Template("Other.pug", "p Independent")
                    ]
                ),
                CreateCompilation(c_entryAndOtherDeclarations)
            );
            TemplateGeneration
                original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New),
                other = AssertLowering(driver, "Other.pug", IncrementalStepRunReason.New);

            driver = Run(driver, CreateCompilation("[assembly: Pug.PugTemplate(\"Replacement.pug\", \"Page\")]\n" + c_otherDeclaration));
            Dictionary<string, string> sources = GeneratedSources(driver);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration replacement = AssertLowering(driver, "Replacement.pug", IncrementalStepRunReason.Modified);
                    Assert.That(AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached), Is.SameAs(other));
                    Assert.That(sources.Keys, Does.Not.Contain(ImplementationName(original)));
                    Assert.That(sources[ImplementationName(replacement)], Does.Contain("Replacement").And.Not.Contain("Old"));
                    Assert.That(sources["Pug.Templates.Export.Page.g.cs"], Does.Contain(replacement.Request!.GeneratedTypeName));
                }
            );
        }
    }
}
