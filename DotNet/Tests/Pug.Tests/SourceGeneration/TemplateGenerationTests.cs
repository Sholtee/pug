/********************************************************************************
* TemplateGenerationTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;
    using Composition;

    [TestFixture]
    internal sealed partial class TemplateGenerationTests : SourceGenerationTestsBase
    {
        #region Private

        private static TemplateDeclaration CreateDeclaration(string path, string member = "Page") => new
        (
            CSharpCompilation.Create("Models", references: new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences).GetSpecialType(SpecialType.System_Object),
            path,
            member,
            Location.None,
            null
        );

        private static TemplateGeneration CreateGeneration(string source) => CreateGeneration([new MemoryAdditionalText("Views/Page.pug", source)]);

        private static TemplateGeneration CreateGeneration(ImmutableArray<AdditionalText> inputs, string prefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix, string templatePath = "Views/Page.pug", string memberName = "Page")
        {
            string projectDirectory = Path.Combine(Path.GetTempPath(), "PugTests");
            AdditionalTemplateFiles templateFiles = new(inputs, projectDirectory, CancellationToken.None);

            return TemplateGeneration.Create
            (
                CreateDeclaration(templatePath, memberName),
                templateFiles,
                new GeneratorOptions
                {
                    ProjectDirectory = projectDirectory,
                    InternalVariableNamePrefix = prefix
                },
                new TemplateCompositionContext(templateFiles.Open, CSharpParseOptions.Default),
                CancellationToken.None
            );
        }
        #endregion

        [Test]
        public static void Equals_EquivalentDependencySnapshotsShouldHaveEqualHashes()
        {
            TemplateGeneration
                first = CreateGeneration("p content"),
                second = CreateGeneration("p content");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first, Is.EqualTo(second));
                    Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
                }
            );
        }

        [Test]
        public static void Equals_ChangedDependencyContentShouldBeUnequal()
        {
            TemplateGeneration
                first = CreateGeneration("p original"),
                second = CreateGeneration("p changed");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first.GenerationKey, Is.EqualTo(second.GenerationKey));
                    Assert.That(first, Is.Not.EqualTo(second));
                }
            );
        }

        [Test]
        public static void Equals_NullShouldBeUnequal() => Assert.That(CreateGeneration("p content").Equals(null), Is.False);

        [Test]
        public static void Equals_SameInstanceShouldBeEqual()
        {
            TemplateGeneration generation = CreateGeneration("p content");
            Assert.That(generation.Equals(generation), Is.True);
        }

        [Test]
        public static void Equals_ShouldInvalidateWhenMissingNestedDependencyIsAdded()
        {
            ImmutableArray<AdditionalText> inputs =
            [
                new MemoryAdditionalText("Views/Page.pug", "include Shared/Child.pug"),
                new MemoryAdditionalText("Views/Shared/Child.pug", "include Leaf.pug")
            ];
            TemplateGeneration
                failed = CreateGeneration(inputs),
                repaired = CreateGeneration(inputs.Add(new MemoryAdditionalText("Views/Shared/Leaf.pug", "p recovered")));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(failed.IsValid, Is.False);
                    Assert.That(repaired.IsValid, Is.True);
                    Assert.That(repaired.GenerationKey, Is.EqualTo(failed.GenerationKey));
                    Assert.That(repaired, Is.Not.EqualTo(failed));
                }
            );
        }

        [TestCase("include Shared.pug")]
        [TestCase("include Shared")]
        [TestCase("extends Shared.pug\nblock content\n  p page")]
        [TestCase("extends Shared\nblock content\n  p page")]
        public static void Equals_ChangedIncludeOrLayoutShouldInvalidateGeneration(string source)
        {
            string body = source.StartsWith("extends", StringComparison.Ordinal) ? "\n  block content" : "\n  p shared";

            TemplateGeneration
                original = CreateGeneration([new MemoryAdditionalText("Views/Page.pug", source), new MemoryAdditionalText("Views/Shared.pug", "div" + body)]),
                changed = CreateGeneration([new MemoryAdditionalText("Views/Page.pug", source), new MemoryAdditionalText("Views/Shared.pug", "section" + body)]);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(original.IsValid, Is.True);
                    Assert.That(changed.IsValid, Is.True);
                    Assert.That(changed.GenerationKey, Is.EqualTo(original.GenerationKey));
                    Assert.That(changed, Is.Not.EqualTo(original));
                }
            );
        }

        [Test]
        public static void Equals_UnrelatedFilesAndRegistrationOrderShouldNotInvalidateGeneration()
        {
            AdditionalText
                entry = new MemoryAdditionalText("Views/Page.pug", "include Shared.pug"),
                shared = new MemoryAdditionalText("Views/Shared.pug", "p shared");

            TemplateGeneration
                original = CreateGeneration([entry, shared, new MemoryAdditionalText("Unused.pug", "p old")]),
                changed = CreateGeneration([new MemoryAdditionalText("Unused.pug", "p new"), shared, entry]);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(changed, Is.EqualTo(original));
                    Assert.That(changed.GetHashCode(), Is.EqualTo(original.GetHashCode()));
                }
            );
        }

        [Test]
        public static void Equals_ChangedPrefixShouldInvalidateGeneration()
        {
            ImmutableArray<AdditionalText> inputs = [new MemoryAdditionalText("Views/Page.pug", "p content")];

            TemplateGeneration
                original = CreateGeneration(inputs),
                changed = CreateGeneration(inputs, prefix: "_custom_");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(changed.GenerationKey, Is.EqualTo(original.GenerationKey));
                    Assert.That(changed.FileFingerprints, Is.EqualTo(original.FileFingerprints));
                    Assert.That(changed, Is.Not.EqualTo(original));
                }
            );
        }

        [Test]
        public static void Equals_ExportAliasShouldReuseGeneration()
        {
            ImmutableArray<AdditionalText> inputs = [new MemoryAdditionalText("Views/Page.pug", "p content")];

            TemplateGeneration
                original = CreateGeneration(inputs),
                alias = CreateGeneration(inputs, memberName: "Alias");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(alias, Is.EqualTo(original));
                    Assert.That(alias.GetHashCode(), Is.EqualTo(original.GetHashCode()));
                }
            );
        }

        [Test]
        public static void Equals_DifferentEntryPathsShouldInvalidateGeneration()
        {
            ImmutableArray<AdditionalText> inputs =
            [
                new MemoryAdditionalText("Views/Page.pug", "p content"),
                new MemoryAdditionalText("Views/Other.pug", "p content")
            ];

            Assert.That(CreateGeneration(inputs), Is.Not.EqualTo(CreateGeneration(inputs, templatePath: "Views/Other.pug")));
        }

    }
}
