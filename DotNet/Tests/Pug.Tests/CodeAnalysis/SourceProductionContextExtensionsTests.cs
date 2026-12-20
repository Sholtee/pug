/********************************************************************************
* SourceProductionContextExtensionsTests.cs                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.CodeAnalysis.Tests
{
    [TestFixture]
    internal sealed class SourceProductionContextExtensionsTests
    {
        #region Private
        private sealed class TestGenerator(Action<SourceProductionContext> produce) : IIncrementalGenerator
        {
            public void Initialize(IncrementalGeneratorInitializationContext context) => context.RegisterSourceOutput
            (
                context.CompilationProvider,
                (productionContext, _) => produce(productionContext)
            );
        }

        private static RoslynDiagnostic CreateDiagnostic(Location location) => RoslynDiagnostic.Create
        (
            "TEST001",
            "Tests",
            "Message",
            RoslynDiagnosticSeverity.Warning,
            RoslynDiagnosticSeverity.Warning,
            true,
            1,
            false,
            location: location
        );

        private static GeneratorDriverRunResult Run(Action<SourceProductionContext> produce) => CSharpGeneratorDriver
            .Create([new TestGenerator(produce).AsSourceGenerator()])
            .RunGenerators(CSharpCompilation.Create("Tests"))
            .GetRunResult();
        #endregion

        [Test]
        public static void AddSource_ShouldEmitCompilationUnitAsUtf8()
        {
            const string c_source = "class Generated {}";
            CompilationUnitSyntax unit = SyntaxFactory.ParseCompilationUnit(c_source);

            GeneratedSourceResult actual = Run(context => context.AddSource("Generated.g.cs", unit))
                .Results.Single()
                .GeneratedSources.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(actual.HintName, Is.EqualTo("Generated.g.cs"));
                    Assert.That(actual.SourceText.ToString(), Is.EqualTo(c_source));
                    Assert.That(actual.SourceText.Encoding, Is.EqualTo(Encoding.UTF8));
                }
            );
        }

        [Test]
        public static void ReportDiagnostics_NullDiagnostics_ShouldReportNothing()
        {
            GeneratorDriverRunResult actual = Run(context => context.ReportDiagnostics(null));

            Assert.That(actual.Results.Single().Diagnostics, Is.Empty);
        }

        [Test]
        public static void ReportDiagnostics_DiagnosticWithoutLocation_ShouldUseFallback()
        {
            Location fallback = Location.Create("fallback.cs", new TextSpan(), new LinePositionSpan());

            RoslynDiagnostic
                diagnostic = CreateDiagnostic(Location.None),
                actual = Run(context => context.ReportDiagnostics([diagnostic], fallback))
                    .Results.Single()
                    .Diagnostics.Single();

            Assert.That(actual.Location, Is.EqualTo(fallback));
        }

        [Test]
        public static void ReportDiagnostics_DiagnosticWithLocation_ShouldPreserveLocation()
        {
            Location
                location = Location.Create("source.cs", new TextSpan(), new LinePositionSpan()),
                fallback = Location.Create("fallback.cs", new TextSpan(), new LinePositionSpan());

            RoslynDiagnostic
                diagnostic = CreateDiagnostic(location),
                actual = Run(context => context.ReportDiagnostics([diagnostic], fallback))
                    .Results.Single()
                    .Diagnostics.Single();

            Assert.That(actual.Location, Is.EqualTo(location));
        }
    }
}
