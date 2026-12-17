/********************************************************************************
* TemplateGenerationTests.Provider.cs                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration.Tests
{
    internal sealed partial class TemplateGenerationTests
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
        #endregion

        [Test]
        public static void CreateProvider_ShouldSkipInvalidDeclarations()
        {
            TemplateDeclaration invalid = new
            (
                null,
                null,
                null,
                Location.None,
                [RoslynDiagnostic.Create(GeneratorDiagnostics.InvalidDeclaration, Location.None, "invalid")]
            );
            CollectingGenerator<TemplateGeneration> collector = CreateCollector([invalid, CreateDeclaration("Views/Page.pug")]);

            GeneratorDriver driver = CreateGenerationDriver
            (
                collector,
                [new MemoryAdditionalText("Views/Page.pug", "p page")]
            )
            .RunGenerators(CSharpCompilation.Create("Consumer"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(collector.Results.Single().Request.TemplatePath, Is.EqualTo("Views/Page.pug"));
                    Assert.That(collector.Results.Single().IsLowered, Is.True);
                }
            );
        }

        [Test]
        public static void CreateProvider_ShouldLowerAliasedInputOnce()
        {
            CollectingGenerator<TemplateGeneration> collector = CreateCollector
            (
                [
                    CreateDeclaration("Views/Page.pug"),
                    CreateDeclaration("Views/Page.pug", "Alias")
                ]
            );

            GeneratorDriver driver = CreateGenerationDriver
            (
                collector,
                [new MemoryAdditionalText("Views/Page.pug", "p page")]
            )
            .RunGenerators(CSharpCompilation.Create("Consumer"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(driver.GetRunResult().Diagnostics, Is.Empty);
                    Assert.That(collector.Results.Single().Request.TemplatePath, Is.EqualTo("Views/Page.pug"));
                    Assert.That(collector.Results.Single().IsLowered, Is.True);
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

