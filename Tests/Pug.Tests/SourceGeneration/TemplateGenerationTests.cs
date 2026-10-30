/********************************************************************************
* TemplateGenerationTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration.Tests
{
    using Compilation;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class TemplateGenerationTests : SourceGenerationTestsBase
    {
        #region Private
        private static CollectingGenerator<TemplateGeneration> CreateCollector(ImmutableArray<TemplateDeclaration> declarations) => new
        (
            context => TemplateGeneration.CreateProvider
            (
                context,
                context.CompilationProvider.Select((_, _) => declarations),
                GeneratorOptions.CreateProvider(context)
            )
            .SelectMany(static (items, _) => items.Values)
        );

        private static CSharpGeneratorDriver CreateGenerationDriver(IIncrementalGenerator collector, ImmutableArray<AdditionalText> files, bool validOptions = true) => CreateDriver
        (
            collector,
            files,
            CreateAnalyzerConfigOptions(validOptions ? Path.Combine(Path.GetTempPath(), "PugTests") : null)
        );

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
                CSharpParseOptions.Default,
                new(),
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
                    Assert.That(lowered.TemplateFiles, Is.SameAs(original.TemplateFiles));
                    Assert.That(lowered.ParseOptions, Is.SameAs(original.ParseOptions));
                    Assert.That(lowered.Request, Is.SameAs(original.Request));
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

            RoslynDiagnostic diagnostic = AssertDiagnostic
            (
                failed,
                "PUG903",
                string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Page.pug")));
                    Assert.That(failed.IsLowered, Is.False);
                    Assert.That(failed.TemplateFiles, Is.SameAs(original.TemplateFiles));
                    Assert.That(failed.ParseOptions, Is.SameAs(original.ParseOptions));
                    Assert.That(failed.Request, Is.SameAs(original.Request));
                    Assert.That(failed, Is.EqualTo(original));
                    Assert.That(failed.GetHashCode(), Is.EqualTo(original.GetHashCode()));
                    Assert.That(original.Diagnostics, Is.Empty);
                }
            );
        }

        [TestCase("?")]
        [TestCase("if\n  p Body")]
        public static void Lower_ShouldPreserveLexicalErrorsWithoutProducingImplementation(string damaged)
        {
            TemplateGeneration
                generation = CreateGeneration("p Before\n" + damaged + "\np After"),
                lowered = generation.Lower(CancellationToken.None);
            RoslynDiagnostic diagnostic = lowered.Diagnostics!.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.IsValid, Is.False);
                    Assert.That(generation.Template!.Tokens, Is.Not.Null);
                    Assert.That(lowered.Template, Is.SameAs(generation.Template));
                    Assert.That(lowered.IsLowered, Is.False);
                    Assert.That(lowered.Implementation, Is.Null);
                    Assert.That(diagnostic.Id, Is.EqualTo("PUG903"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Page.pug")));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(1));
                    Assert.That(lowered.Diagnostics!.Select(static item => item.ToString()), Is.EqualTo(generation.Diagnostics!.Select(static item => item.ToString())));
                }
            );
        }

        // Composition diagnostics precede independently discovered parser errors, even when their
        // source locations are later in the template. A valid sibling makes the trailing else
        // independent of the damaged statement. The original composition remains reusable.
        [TestCase("?", 0, 3)]
        [TestCase("if\n  p Body", 2, 4)]
        [TestCase("include Missing.pug", 0, 3)]
        public static void Lower_ShouldAppendParserErrorsToUpstreamDiagnostics(string damaged, int upstreamErrorColumn, int lastErrorLine)
        {
            TemplateGeneration
                generation = CreateGeneration("div#first#second\n" + damaged + "\np Valid\nelse"),
                lowered = generation.Lower(CancellationToken.None),
                repeated = generation.Lower(CancellationToken.None);
            RoslynDiagnostic[] diagnostics = [.. lowered.Diagnostics!];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(generation.Template!.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(generation.Template.Tokens, Is.Not.Null);
                    Assert.That(lowered.Template, Is.SameAs(generation.Template));
                    Assert.That(lowered.FileFingerprints, Is.SameAs(generation.FileFingerprints));
                    Assert.That(lowered.Implementation, Is.Null);
                    Assert.That(lowered.IsValid, Is.False);
                    Assert.That(diagnostics, Has.Length.EqualTo(3));
                    Assert.That(diagnostics[0].ToString(), Is.EqualTo(generation.Diagnostics!.Single().ToString()));
                    Assert.That(diagnostics.Select(static item => item.Id), Is.All.EqualTo("PUG903"));
                    Assert.That(diagnostics.Select(static item => item.Severity), Is.All.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static item => item.Location.GetLineSpan().StartLinePosition.Line), Is.EqualTo(new[] { 1, 0, lastErrorLine }));
                    Assert.That(diagnostics.Select(static item => item.Location.GetLineSpan().StartLinePosition.Character), Is.EqualTo(new[] { upstreamErrorColumn, 9, 0 }));
                    Assert.That(diagnostics.Select(static item => item.Location.GetLineSpan().Path), Is.All.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Page.pug")));
                    Assert.That(diagnostics[1].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(diagnostics[2].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                    Assert.That(repeated.Diagnostics!.Select(static item => item.ToString()), Is.EqualTo(diagnostics.Select(static item => item.ToString())));
                }
            );
        }

        // A missing condition leaves the if token available, so the parser must also
        // diagnose its missing indentation before the unindented sibling.
        [Test]
        public static void Lower_ShouldDiagnoseMissingBodyAfterMissingCondition()
        {
            TemplateGeneration
                generation = CreateGeneration("p Before\nif\np After"),
                lowered = generation.Lower(CancellationToken.None);
            RoslynDiagnostic[] diagnostics = [.. lowered.Diagnostics!];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(2));
                    Assert.That(diagnostics[0].ToString(), Is.EqualTo(generation.Diagnostics!.Single().ToString()));
                    Assert.That(diagnostics.Select(static item => item.Severity), Is.All.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostics[1].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics[1].Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(2));
                    Assert.That(diagnostics[1].Location.GetLineSpan().StartLinePosition.Character, Is.EqualTo(0));
                    Assert.That(lowered.Implementation, Is.Null);
                }
            );
        }

        // Current source producers emit errors; inject an upstream warning to exercise the
        // generation boundary's severity and source-location contract on a successful template.
        [Test]
        public static void Lower_ShouldPreserveWarningsWhileProducingImplementation()
        {
            TemplateGeneration generation = CreateGeneration("p content");
            Diagnostic warning = new
            (
                "TEST001",
                "Earlier warning",
                DiagnosticSeverity.Warning,
                new SourceLocation(1, 3),
                new SourceDocument("Views/Page.pug", Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Page.pug"))
            )
            {
                Origin = DiagnosticOrigin.Composition
            };
            generation = generation with
            {
                Template = new(generation.Template!.Tokens, generation.Template.Usings, [warning], generation.Template.Dependencies)
            };

            TemplateGeneration lowered = generation.Lower(CancellationToken.None);
            RoslynDiagnostic diagnostic = lowered.Diagnostics!.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(lowered.IsLowered, Is.True);
                    Assert.That(lowered.Implementation, Is.Not.Null);
                    Assert.That(lowered.Template, Is.SameAs(generation.Template));
                    Assert.That(diagnostic.Id, Is.EqualTo("PUG903"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(RoslynDiagnosticSeverity.Warning));
                    Assert.That(diagnostic.GetMessage(Resources.Culture), Is.EqualTo(warning.Message));
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(warning.Document!.FilePath));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(0));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Character, Is.EqualTo(2));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Lower_ShouldPreserveUnavailableCompositionWithoutParsing(bool canceled)
        {
            TemplateGeneration generation = CreateGeneration("extends Missing.pug\nblock content\n  div#first#second\n  include Hidden.pug\n  else");
            Assert.That(generation.Template!.Tokens, Is.Null);

            TemplateGeneration lowered = generation.Lower(new CancellationToken(canceled));
            RoslynDiagnostic diagnostic = lowered.Diagnostics!.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(lowered, Is.SameAs(generation));
                    Assert.That(lowered.Implementation, Is.Null);
                    Assert.That(diagnostic.Id, Is.EqualTo("PUG903"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostic.GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.TemplateTokenReader_ExtendsSourceResolutionFailed, "Missing.pug")));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(0));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Character, Is.EqualTo(0));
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
                "PUG902",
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
                lowered = failed.Lower(CancellationToken.None),
                repaired = CreateGeneration(inputs.Add(new MemoryAdditionalText("Views/Shared/Leaf.pug", "p recovered")));

            RoslynDiagnostic diagnostic = AssertDiagnostic
            (
                failed,
                "PUG903",
                string.Format(Resources.Culture, Resources.TemplateTokenReader_IncludeSourceResolutionFailed, "Leaf.pug")
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Shared", "Child.pug")));
                    Assert.That(failed.FileFingerprints, Has.Count.EqualTo(3));
                    Assert.That(failed.FileFingerprints, Does.Contain(files.GetFingerprint("Views/Shared/Leaf.pug")));
                    Assert.That(failed.Template!.Tokens, Is.Not.Null);
                    Assert.That(lowered.Implementation, Is.Null);
                    Assert.That(lowered.Template, Is.SameAs(failed.Template));
                    Assert.That(lowered.Diagnostics!.Select(static item => item.ToString()), Is.EqualTo(failed.Diagnostics!.Select(static item => item.ToString())));
                    Assert.That(repaired.IsValid, Is.True);
                    Assert.That(repaired.GenerationKey, Is.EqualTo(failed.GenerationKey));
                    Assert.That(repaired, Is.Not.EqualTo(failed));
                    Assert.That(repaired.Lower(CancellationToken.None).IsLowered, Is.True);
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

        [TestCase("p content")]
        [TestCase("?\np content")]
        public static void Lower_ShouldPropagateCancellationWhenContentIsAvailable(string source)
        {
            TemplateGeneration generation = CreateGeneration(source);
            CancellationToken cancellationToken = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => generation.Lower(cancellationToken))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static void CreateProvider_ShouldSkipInvalidDeclarationsAndLowerEachDistinctInputOnce()
        {
            TemplateDeclaration first = CreateDeclaration("Views/Page.pug");

            CollectingGenerator<TemplateGeneration> collector = CreateCollector
            (
                [
                    first with { Diagnostics = [RoslynDiagnostic.Create(GeneratorDiagnostics.InvalidDeclaration, Location.None, "invalid")] },
                    first,
                    first with { MemberName = "Alias" },
                    CreateDeclaration("Views/Other.pug", "Other")
                ]
            );

            GeneratorDriver driver =
                CreateGenerationDriver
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
                    Assert.That(collector.Results.Select(static generation => generation.GenerationKey), Is.EquivalentTo(new[] { first.GenerationKey, CreateDeclaration("Views/Other.pug").GenerationKey }));
                    Assert.That(collector.Results.All(static generation => generation.IsLowered), Is.True);
                }
            );
        }

        [TestCase("entry")]
        [TestCase("include")]
        [TestCase("extends")]
        public static void CreateProvider_ConsumerPreprocessorSymbolsShouldControlParsingAndRecoverFromFailure(string inputKind)
        {
            const string c_source = "-\n  #if FEATURE\n  var title = ;\n  #else\n  var title = \"content\";\n  #endif\np= title";
            CollectingGenerator<TemplateGeneration> collector = CreateCollector([CreateDeclaration("Views/Page.pug")]);
            CSharpCompilation compilation = CSharpCompilation.Create("Consumer");

            GeneratorDriver driver = CreateGenerationDriver
            (
                collector,
                [
                    new MemoryAdditionalText("Views/Page.pug", inputKind is "entry" ? c_source : $"{inputKind} Shared.pug"),
                    new MemoryAdditionalText("Views/Shared.pug", c_source)
                ]
            )
            .WithUpdatedParseOptions(new CSharpParseOptions(preprocessorSymbols: ["FEATURE"]))
            .RunGenerators(compilation);

            TemplateGeneration failed = collector.Results.Single();

            collector.Results.Clear();
            driver = driver.WithUpdatedParseOptions(new CSharpParseOptions()).RunGenerators(compilation);

            TemplateGeneration recovered = collector.Results.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(failed.IsLowered, Is.False);
                    Assert.That(failed.Diagnostics, Has.Some.Property(nameof(RoslynDiagnostic.Severity)).EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(recovered.IsLowered, Is.True);
                    Assert.That(recovered, Is.Not.EqualTo(failed));
                }
            );
        }

        [TestCase("p content")]
        [TestCase("else\n  p orphan")]
        public static void CreateProvider_ChangedLanguageVersionShouldInvalidateSuccessOrFailure(string source)
        {
            CollectingGenerator<TemplateGeneration> collector = CreateCollector([CreateDeclaration("Views/Page.pug")]);
            CSharpCompilation compilation = CSharpCompilation.Create("Consumer");
            GeneratorDriver driver = CreateGenerationDriver(collector, [new MemoryAdditionalText("Views/Page.pug", source)])
                .WithUpdatedParseOptions(new CSharpParseOptions(LanguageVersion.CSharp10))
                .RunGenerators(compilation);
            TemplateGeneration original = collector.Results.Single();

            collector.Results.Clear();
            driver = driver.WithUpdatedParseOptions(new CSharpParseOptions(LanguageVersion.CSharp11)).RunGenerators(compilation);

            TemplateGeneration updated = collector.Results.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(original.IsLowered, Is.EqualTo(source is "p content"));
                    Assert.That(updated.IsLowered, Is.EqualTo(original.IsLowered));
                    Assert.That(updated, Is.Not.EqualTo(original));
                }
            );
        }

        [TestCase(false, true)]
        [TestCase(true, false)]
        public static void CreateProvider_ChangedPreprocessorSymbolsShouldRegenerateActiveBranch(bool initiallyEnabled, bool updatedEnabled)
        {
            const string c_source = "-\n  #if FEATURE\n  var title = \"enabled\";\n  #else\n  var title = \"disabled\";\n  #endif\np= title";
            CollectingGenerator<TemplateGeneration> collector = CreateCollector([CreateDeclaration("Views/Page.pug")]);
            CSharpCompilation compilation = CSharpCompilation.Create("Consumer");
            GeneratorDriver driver = CreateGenerationDriver(collector, [new MemoryAdditionalText("Views/Page.pug", c_source)])
                .WithUpdatedParseOptions(new CSharpParseOptions(preprocessorSymbols: initiallyEnabled ? ["FEATURE"] : []))
                .RunGenerators(compilation);
            TemplateGeneration original = collector.Results.Single();

            collector.Results.Clear();
            driver = driver.WithUpdatedParseOptions(new CSharpParseOptions(preprocessorSymbols: updatedEnabled ? ["FEATURE"] : [])).RunGenerators(compilation);

            TemplateGeneration updated = collector.Results.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(ActiveTitle(original), Is.EqualTo(initiallyEnabled ? "\"enabled\"" : "\"disabled\""));
                    Assert.That(ActiveTitle(updated), Is.EqualTo(updatedEnabled ? "\"enabled\"" : "\"disabled\""));
                    Assert.That(updated, Is.Not.EqualTo(original));
                }
            );

            static string ActiveTitle(TemplateGeneration generation) => generation.Implementation!
                .DescendantNodes()
                .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.VariableDeclaratorSyntax>()
                .Single(static variable => variable.Identifier.ValueText is "title")
                .Initializer!.Value.ToString();
        }

        [TestCase("p content")]
        [TestCase("else\n  p orphan")]
        public static void CreateProvider_EquivalentParseOptionsShouldReuseSuccessOrFailure(string source)
        {
            CollectingGenerator<TemplateGeneration> collector = CreateCollector([CreateDeclaration("Views/Page.pug")]);
            CSharpCompilation compilation = CSharpCompilation.Create("Consumer");
            GeneratorDriver driver = CreateGenerationDriver(collector, [new MemoryAdditionalText("Views/Page.pug", source)])
                .WithUpdatedParseOptions(new CSharpParseOptions(LanguageVersion.CSharp11, preprocessorSymbols: ["FEATURE"]))
                .RunGenerators(compilation);

            Assert.That(collector.Results.Single().IsLowered, Is.EqualTo(source is "p content"));
            collector.Results.Clear();

            driver = driver.WithUpdatedParseOptions(new CSharpParseOptions(LanguageVersion.CSharp11, preprocessorSymbols: ["FEATURE"])).RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(collector.Results, Is.Empty, "Equivalent parse options should preserve the cached output.");
                }
            );
        }

        [Test]
        public static void CreateProvider_InvalidOptionsShouldProduceNoGenerations()
        {
            CollectingGenerator<TemplateGeneration> collector = CreateCollector([CreateDeclaration("Views/Page.pug")]);

            GeneratorDriver driver = CreateGenerationDriver(collector, [], validOptions: false).RunGenerators(CSharpCompilation.Create("Consumer"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(collector.Results, Is.Empty);
                }
            );
        }

        [TestCase("p content")]
        [TestCase("else\n  p orphan")]
        [TestCase("?\np Valid\nelse")]
        [TestCase("include Missing.pug\nelse")]
        public static void CreateProvider_UnrelatedEditShouldReuseSuccessfulOrFailedLowering(string source)
        {
            CollectingGenerator<TemplateGeneration> collector = CreateCollector([CreateDeclaration("Views/Page.pug")]);

            AdditionalText unrelated = new MemoryAdditionalText("Unused.pug", "p original");

            GeneratorDriver driver = CreateGenerationDriver(collector, [new MemoryAdditionalText("Views/Page.pug", source), unrelated]);

            CSharpCompilation compilation = CSharpCompilation.Create("Consumer");

            driver = driver.RunGenerators(compilation);

            TemplateGeneration original = collector.Results.Single();

            collector.Results.Clear();

            driver = driver.ReplaceAdditionalText(unrelated, new MemoryAdditionalText("Unused.pug", "p changed")).RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(original.IsLowered, Is.EqualTo(source is "p content"));
                    Assert.That(collector.Results, Is.Empty, "Equal inputs should keep the output callback cached, including failed lowering.");
                }
            );
        }

        [Test]
        public static void CreateProvider_AddingMissingDependencyShouldReplaceCachedFailure()
        {
            CollectingGenerator<TemplateGeneration> collector = CreateCollector([CreateDeclaration("Views/Page.pug")]);

            GeneratorDriver driver = CreateGenerationDriver(collector, [new MemoryAdditionalText("Views/Page.pug", "include Shared.pug")]);

            CSharpCompilation compilation = CSharpCompilation.Create("Consumer");

            driver = driver.RunGenerators(compilation);

            TemplateGeneration failed = collector.Results.Single();

            collector.Results.Clear();

            driver = driver.AddAdditionalTexts([new MemoryAdditionalText("Views/Shared.pug", "p recovered")]).RunGenerators(compilation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(failed.IsValid, Is.False);
                    Assert.That(collector.Results.Single().IsLowered, Is.True);
                    Assert.That(collector.Results.Single(), Is.Not.EqualTo(failed));
                }
            );
        }
    }
}
