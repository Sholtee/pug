/********************************************************************************
* PugSourceGeneratorTests.Regeneration.Models.cs                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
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
                    Template("Entry.pug", entryTemplate),
                    Template("Other.pug", "p Independent")
                ]
            ),
            compilation
        );
        #endregion

        [Test]
        public static void PugSourceGenerator_ChangedDataTypeShouldReplaceImplementationAndCatalogSignature()
        {
            const string c_models = "\npublic sealed class FirstData { }\npublic sealed class SecondData { }";
            GeneratorDriver driver = RunEntryTemplate
            (
                CreateCompilation("[assembly: Pug.PugTemplate(\"Entry.pug\", typeof(FirstData), \"Page\")]" + c_models)
            );
            TemplateGeneration original = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.New);

            driver = Run(driver, CreateCompilation("[assembly: Pug.PugTemplate(\"Entry.pug\", typeof(SecondData), \"Page\")]" + c_models));
            Dictionary<string, string> sources = GeneratedSources(driver);

            Assert.Multiple
            (
                () =>
                {
                    TemplateGeneration changed = AssertLowering(driver, "Entry.pug", IncrementalStepRunReason.Modified);
                    Assert.That(sources.Keys, Does.Not.Contain(ImplementationName(original)));
                    Assert.That(sources[ImplementationName(changed)], Does.Contain("global::SecondData").And.Not.Contain("global::FirstData"));
                    Assert.That(sources["Pug.Templates.Export.Page.g.cs"], Does.Contain("global::SecondData").And.Not.Contain("global::FirstData"));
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

        [Test]
        public static void PugSourceGenerator_ChangedPropertyTypeShouldRetainInferredLocal([Values] bool inherited)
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

        [TestCase("private int _value; public int Value => _value;", "private int _value; public ref int Value => ref _value;")]
        [TestCase("public struct Item { } public Item Value => default;", "public ref struct Item { } public Item Value => default;")]
        public static void PugSourceGenerator_ChangedPropertyFlagsShouldInvalidateLowering(string before, string after)
        {
            GeneratorDriver original = RunModelTemplates
            (
                CreateModelCompilation(before),
                "p= Value"
            );

            GeneratorDriver updated = original.RunGenerators
            (
                CreateModelCompilation(after)
            );

            AssertLowering(updated, "Entry.pug", IncrementalStepRunReason.Modified);
            Assert.That(updated.GetRunResult().Diagnostics.Single().Id, Is.EqualTo("PUG026"));
        }

        [Test]
        public static void PugSourceGenerator_MovingPropertyToBaseTypeShouldRefreshReceiver()
        {
            const string c_property = "public string Name => \"Page\";";
            GeneratorDriver original = RunModelTemplates
            (
                CreateModelCompilation(c_property),
                "p= Name"
            );

            GeneratorDriver updated = Run
            (
                original,
                CreateModelCompilation(c_property, inherited: true)
            );
            TemplateGeneration changed = AssertLowering(updated, "Entry.pug", IncrementalStepRunReason.Modified);

            Assert.That(changed.Request.DataProperties["Name"].ReceiverType?.ToString(), Is.EqualTo("global::BaseData"));
        }

        [Test]
        public static void PugSourceGenerator_UnchangedModelShapeShouldReuseCompositionAndLowering([Values] bool editGetter)
        {
            CSharpCompilation compilation = CreateModelCompilation("public string Name => \"Before\";");
            GeneratorDriver original = RunModelTemplates(compilation, "p= Name");
            CSharpCompilation updated = editGetter
                ? CreateModelCompilation("public string Name => \"After\";")
                : compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("internal sealed class Unrelated { }", path: VirtualPath("Unrelated.cs")));

            GeneratorDriver driver = Run(original, updated);
            IncrementalStepRunReason[] compositionReasons = driver
                .GetRunResult()
                .Results.Single()
                .TrackedSteps["TemplateComposition"]
                .SelectMany(static step => step.Outputs)
                .Select(static output => output.Reason)
                .ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.GetTypeByMetadataName("PageData"), Is.Not.SameAs(compilation.GetTypeByMetadataName("PageData")));
                    Assert.That(compositionReasons, Has.Length.EqualTo(2).And.All.EqualTo(IncrementalStepRunReason.Cached));
                    AssertGenerationUnchanged(original, driver, expectedLowered: true);
                    AssertLowering(driver, "Other.pug", IncrementalStepRunReason.Cached);
                }
            );
        }
    }
}
