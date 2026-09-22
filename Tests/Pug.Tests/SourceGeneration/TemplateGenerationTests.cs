/********************************************************************************
* TemplateGenerationTests.cs                                                    *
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
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Moq;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class TemplateGenerationTests : SourceGenerationTestsBase
    {
        #region Private

        private sealed class GenerationCollector(ImmutableArray<TemplateDeclaration> declarations) : IIncrementalGenerator
        {
            public List<TemplateGeneration> Generations { get; } = [];

            public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput
            (
                TemplateGeneration.ReadAll
                (
                    context,
                    context.CompilationProvider.Select((_, _) => declarations),
                    GeneratorOptions.ReadAll(context)
                ),
                (_, generation) => Generations.Add(generation)
            );
        }

        private sealed class TestAnalyzerConfigOptions(bool valid) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, out string value)
            {
                value = Path.Combine(Path.GetTempPath(), "PugTests");
                return valid && key is "build_property.MSBuildProjectDirectory";
            }
        }

        private static CSharpGeneratorDriver CreateDriver(GenerationCollector collector, ImmutableArray<AdditionalText> files, bool validOptions = true)
        {
            Mock<AnalyzerConfigOptionsProvider> mock = new(MockBehavior.Strict);
            mock
                .Setup(provider => provider.GlobalOptions)
                .Returns(new TestAnalyzerConfigOptions(validOptions));

            AnalyzerConfigOptionsProvider options = mock.Object;

            return CSharpGeneratorDriver.Create
            (
                [collector.AsSourceGenerator()],
                additionalTexts: files,
                optionsProvider: options
            );
        }

        private static TemplateDeclaration CreateDeclaration(string path, string member = "Page") => new
        (
            CSharpCompilation.Create("Models", references: DependencyCollector.CreateDefault().References).GetSpecialType(SpecialType.System_Object),
            path,
            member,
            Location.None,
            null
        );

        private sealed class MemoryAdditionalText(string path, string? content) : AdditionalText
        {
            public override string Path { get; } = path;

            public override SourceText? GetText(CancellationToken cancellationToken = default) => content is null ? null : SourceText.From(content);
        }

        private static TemplateGeneration CreateGeneration(string source) => CreateGeneration([new MemoryAdditionalText("Views/Page.pug", source)]);

        private static TemplateGeneration CreateGeneration(ImmutableArray<AdditionalText> inputs, string prefix = CodeGenerationOptions.DefaultInternalVariableNamePrefix, string templatePath = "Views/Page.pug", string memberName = "Page")
        {
            string projectDirectory = Path.Combine(Path.GetTempPath(), "PugTests");

            return TemplateGeneration.Create
            (
                new TemplateDeclaration
                (
                    CSharpCompilation
                        .Create("TemplateGenerationTests", references: DependencyCollector.CreateDefault().References)
                        .GetSpecialType(SpecialType.System_Object),
                    templatePath,
                    memberName,
                    Location.None,
                    null
                ),
                new AdditionalTemplateFiles(inputs, projectDirectory, CancellationToken.None),
                new GeneratorOptions
                {
                    ProjectDirectory = projectDirectory,
                    InternalVariableNamePrefix = prefix
                }, 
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
        public static void Lower_CachedGenerationShouldPreserveInputsAndProduceImplementation()
        {
            TemplateGeneration
                original = CreateGeneration("p content"),
                lowered = original.Lower(CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(lowered.IsLowered, Is.True);
                    Assert.That(lowered.Implementation, Is.Not.Null);
                    Assert.That(lowered, Is.EqualTo(original));
                    Assert.That(lowered.GetHashCode(), Is.EqualTo(original.GetHashCode()));
                    Assert.That(original.Implementation, Is.Null);
                }
            );
        }

        [Test]
        public static void Lower_CachedGenerationShouldPreserveInputsWhenReportingFailure()
        {
            TemplateGeneration
                original = CreateGeneration("else\n  p orphan"),
                failed = original.Lower(CancellationToken.None);

            Diagnostic diagnostic = AssertDiagnostic
            (
                failed,
                "PUG003",
                string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Page.pug")));
                    Assert.That(failed.IsLowered, Is.False);
                    Assert.That(failed, Is.EqualTo(original));
                    Assert.That(failed.GetHashCode(), Is.EqualTo(original.GetHashCode()));
                    Assert.That(original.Diagnostics, Is.Null);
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

        [TestCase(false)]
        [TestCase(true)]
        public static void Create_MissingOrUnreadableEntryShouldReportMissingInputAndTrackDependency(bool registered)
        {
            TemplateGeneration generation = CreateGeneration(registered ? [new MemoryAdditionalText("Views/Page.pug", null)] : []);

            AdditionalTemplateFiles files = new
            (
                registered ? [new MemoryAdditionalText("Views/Page.pug", null)] : [],
                Path.Combine(Path.GetTempPath(), "PugTests"),
                CancellationToken.None
            );

            AssertDiagnostic
            (
                generation,
                "PUG002",
                string.Format(Resources.Culture, Resources.SourceGenerator_MissingInput, "Views/Page.pug"),
                Location.None
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.IsLowered, Is.False);
                    Assert.That(generation.Template, Is.Null);
                    Assert.That(generation.FileFingerprints, Is.EqualTo(new[] { files.GetFingerprint("Views/Page.pug") }));
                    Assert.That(generation.Lower(CancellationToken.None), Is.SameAs(generation));
                }
            );
        }

        [Test]
        public static void Create_RepeatedNestedIncludesShouldTrackEachDependencyOnceInSortedOrder()
        {
            ImmutableArray<AdditionalText> inputs =
            [
                new MemoryAdditionalText("Views/Page.pug", "include Shared/Child.pug\ninclude Shared/Child.pug"),
                new MemoryAdditionalText("Views/Shared/Child.pug", "include Leaf.pug"),
                new MemoryAdditionalText("Views/Shared/Leaf.pug", "p leaf"),
                new MemoryAdditionalText("Views/Unused.pug", "p unused")
            ];

            AdditionalTemplateFiles files = new(inputs, Path.Combine(Path.GetTempPath(), "PugTests"), CancellationToken.None);

            TemplateGeneration generation = CreateGeneration(inputs);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.IsValid, Is.True);
                    Assert.That
                    (
                        generation.FileFingerprints,
                        Is.EqualTo
                        (
                            ((string[]) ["Views/Page.pug", "Views/Shared/Child.pug", "Views/Shared/Leaf.pug"])
                                .Select(files.GetFingerprint)
                                .OrderBy(static fingerprint => fingerprint, StringComparer.Ordinal)
                        )
                    );
                }
            );
        }

        [Test]
        public static void Create_MissingNestedIncludeShouldTrackEncounteredDependenciesAndInvalidateWhenAdded()
        {
            ImmutableArray<AdditionalText> inputs =
            [
                new MemoryAdditionalText("Views/Page.pug", "include Shared/Child.pug"),
                new MemoryAdditionalText("Views/Shared/Child.pug", "include Leaf.pug")
            ];

            AdditionalTemplateFiles files = new(inputs, Path.Combine(Path.GetTempPath(), "PugTests"), CancellationToken.None);

            TemplateGeneration
                failed = CreateGeneration(inputs),
                repaired = CreateGeneration(inputs.Add(new MemoryAdditionalText("Views/Shared/Leaf.pug", "p recovered")));

            Diagnostic diagnostic = AssertDiagnostic
            (
                failed,
                "PUG003",
                string.Format(Resources.Culture, Resources.TemplateTokenReader_IncludeSourceResolutionFailed, "Leaf.pug")
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Shared", "Child.pug")));
                    Assert.That(failed.FileFingerprints, Has.Count.EqualTo(3));
                    Assert.That(failed.FileFingerprints, Does.Contain(files.GetFingerprint("Views/Shared/Leaf.pug")));
                    Assert.That(failed.Lower(CancellationToken.None), Is.SameAs(failed));
                    Assert.That(repaired.IsValid, Is.True);
                    Assert.That(repaired.GenerationKey, Is.EqualTo(failed.GenerationKey));
                    Assert.That(repaired, Is.Not.EqualTo(failed));
                    Assert.That(repaired.Lower(CancellationToken.None).IsLowered, Is.True);
                }
            );
        }

        [TestCase("include Shared.pug")]
        [TestCase("extends Shared.pug\nblock content\n  p page")]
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

        [Test]
        public static void Lower_CancellationShouldPropagate()
        {
            TemplateGeneration generation = CreateGeneration("p content");

            Assert.Throws<OperationCanceledException>(() => generation.Lower(new CancellationToken(true)));
        }

        [Test]
        public static void ReadAll_ShouldSkipInvalidDeclarationsAndLowerEachDistinctInputOnce()
        {
            TemplateDeclaration first = CreateDeclaration("Views/Page.pug");

            GenerationCollector collector = new
            (
                [
                    first with { Diagnostics = [Diagnostic.Create(GeneratorDiagnostics.InvalidDeclaration, Location.None, "invalid")] },
                    first,
                    first with { MemberName = "Alias" },
                    CreateDeclaration("Views/Other.pug", "Other")
                ]
            );

            GeneratorDriver driver = 
                CreateDriver
                (
                    collector,
                    [new MemoryAdditionalText("Views/Page.pug", "p page"), new MemoryAdditionalText("Views/Other.pug", "p other")]
                )
                .RunGenerators(CSharpCompilation.Create("Consumer"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(collector.Generations.Select(static generation => generation.GenerationKey), Is.EqualTo(new[] { first.GenerationKey, CreateDeclaration("Views/Other.pug").GenerationKey }));
                    Assert.That(collector.Generations.All(static generation => generation.IsLowered), Is.True);
                }
            );
        }

        [Test]
        public static void ReadAll_InvalidOptionsShouldProduceNoGenerations()
        {
            GenerationCollector collector = new([CreateDeclaration("Views/Page.pug")]);

            GeneratorDriver driver = CreateDriver(collector, [], validOptions: false).RunGenerators(CSharpCompilation.Create("Consumer"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(collector.Generations, Is.Empty);
                }
            );
        }

        [TestCase("p content")]
        [TestCase("else\n  p orphan")]
        public static void ReadAll_UnrelatedEditShouldReuseSuccessfulOrFailedLowering(string source)
        {
            GenerationCollector collector = new([CreateDeclaration("Views/Page.pug")]);

            AdditionalText unrelated = new MemoryAdditionalText("Unused.pug", "p original");

            GeneratorDriver driver = CreateDriver(collector, [new MemoryAdditionalText("Views/Page.pug", source), unrelated]);

            CSharpCompilation compilation = CSharpCompilation.Create("Consumer");

            driver = driver.RunGenerators(compilation);

            TemplateGeneration original = collector.Generations.Single();

            collector.Generations.Clear();

            driver = driver.ReplaceAdditionalText(unrelated, new MemoryAdditionalText("Unused.pug", "p changed")).RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(original.IsLowered, Is.EqualTo(source is "p content"));
                    Assert.That(collector.Generations, Is.Empty, "Equal inputs should keep the output callback cached, including failed lowering.");
                }
            );
        }

        [Test]
        public static void ReadAll_AddingMissingDependencyShouldReplaceCachedFailure()
        {
            GenerationCollector collector = new([CreateDeclaration("Views/Page.pug")]);

            GeneratorDriver driver = CreateDriver(collector, [new MemoryAdditionalText("Views/Page.pug", "include Shared.pug")]);

            CSharpCompilation compilation = CSharpCompilation.Create("Consumer");

            driver = driver.RunGenerators(compilation);

            TemplateGeneration failed = collector.Generations.Single();

            collector.Generations.Clear();

            driver = driver.AddAdditionalTexts([new MemoryAdditionalText("Views/Shared.pug", "p recovered")]).RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(failed.IsValid, Is.False);
                    Assert.That(collector.Generations.Single().IsLowered, Is.True);
                    Assert.That(collector.Generations.Single(), Is.Not.EqualTo(failed));
                }
            );
        }
    }
}
