/********************************************************************************
* CompilerTests.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal static class CompilerTests
    {
        #region Private
        private const string c_targetTypeNew = "public static class GeneratedType { public static string Create() => new('x', 3); }";

        private static CSharpCompilation CreateCompilation(string source, CSharpParseOptions? parseOptions = null) => Compiler.CreateCompilation
        (
            CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest)).GetCompilationUnitRoot(),
            $"Pug.Generated.{Guid.NewGuid():N}",
            new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences,
            parseOptions
        );
        #endregion

        [Test]
        public static void TryEmit_ShouldProduceRewoundAssemblyImage()
        {
            using MemoryStream output = new();
            DiagnosticBag diagnostics = new();

            bool success = Compiler.TryEmit(CreateCompilation("public sealed class GeneratedType { }"), output, diagnostics);

            Assert.Multiple(() =>
            {
                Assert.That(success, Is.True);
                Assert.That(diagnostics.HasErrors, Is.False);
                Assert.That(output.Position, Is.Zero);
                Assert.That(Assembly.Load(output.ToArray()).GetExportedTypes().Single().Name, Is.EqualTo("GeneratedType"));
            });
        }

        [Test]
        public static void TryEmit_ShouldAcceptNonSeekableOutput()
        {
            Mock<MemoryStream> output = new() { CallBase = true };
            using MemoryStream owned = output.Object;
            output.SetupGet(stream => stream.CanSeek).Returns(false);
            DiagnosticBag diagnostics = new();

            bool success = Compiler.TryEmit(CreateCompilation("public sealed class GeneratedType { }"), output.Object, diagnostics);

            Assert.That(success, Is.True);
            output.Verify(stream => stream.Seek(It.IsAny<long>(), It.IsAny<SeekOrigin>()), Times.Never);
        }

        [Test]
        public static void Compilation_ShouldPropagateCancellation([Values] bool emit)
        {
            CancellationToken cancellationToken = new(canceled: true);
            CSharpCompilation compilation = CreateCompilation("public sealed class GeneratedType { }");
            DiagnosticBag diagnostics = new();
            using MemoryStream output = new();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() =>
            {
                if (emit)
                    Compiler.TryEmit(compilation, output, diagnostics, cancellationToken);
                else
                    Compiler.GetDiagnostics(compilation, diagnostics, cancellationToken);
            })!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static void TryEmit_ShouldRetainWarningsAlongsideErrors()
        {
            using MemoryStream output = new();
            DiagnosticBag diagnostics = new();

            bool success = Compiler.TryEmit(CreateCompilation("public class BrokenType { private int unused; public MissingType Field; }"), output, diagnostics);

            Assert.Multiple(() =>
            {
                Assert.That(success, Is.False);
                Assert.That(diagnostics, Has.Some.Property(nameof(SourceDiagnostic.Code)).EqualTo("CS0246"));
                Assert.That(diagnostics, Has.Some.Property(nameof(SourceDiagnostic.Code)).EqualTo("CS0169"));
                Assert.That(diagnostics.Select(diagnostic => diagnostic.Origin), Is.All.EqualTo(SourceDiagnosticOrigin.Compilation));
            });
        }

        [TestCase("public sealed class BrokenType {", "CS1513")]
        [TestCase("public sealed class BrokenType : MissingType { }", "CS0246")]
        [TestCase("public sealed class BrokenType { public int M() => Missing; }", "CS0103")]
        public static void GetDiagnostics_ShouldReportCSharpErrors(string source, string code)
        {
            DiagnosticBag diagnostics = new();

            Compiler.GetDiagnostics(CreateCompilation(source), diagnostics);

            Assert.That(diagnostics, Has.Some.Property(nameof(SourceDiagnostic.Code)).EqualTo(code));
        }

        [TestCase(ReportDiagnostic.Hidden, SourceDiagnosticSeverity.Hidden)]
        [TestCase(ReportDiagnostic.Info, SourceDiagnosticSeverity.Information)]
        [TestCase(ReportDiagnostic.Warn, SourceDiagnosticSeverity.Warning)]
        [TestCase(ReportDiagnostic.Error, SourceDiagnosticSeverity.Error)]
        public static void GetDiagnostics_ShouldPreserveRoslynSeverity(ReportDiagnostic report, SourceDiagnosticSeverity expected)
        {
            CSharpCompilation compilation = CreateCompilation("public class GeneratedType { private int unused; }");
            compilation = compilation.WithOptions(compilation.Options.WithSpecificDiagnosticOptions(new Dictionary<string, ReportDiagnostic> { ["CS0169"] = report }));
            DiagnosticBag diagnostics = new();

            Compiler.GetDiagnostics(compilation, diagnostics);

            Assert.That(diagnostics.Single(diagnostic => diagnostic.Code == "CS0169").Severity, Is.EqualTo(expected));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Compilation_ShouldPreserveMappedLocations(bool emit)
        {
            CSharpCompilation compilation = CreateCompilation("#line 7 \"Template.pug\"\r\npublic class BrokenType { public MissingType Field; }");
            DiagnosticBag diagnostics = new();
            using MemoryStream output = new();

            if (emit)
                Compiler.TryEmit(compilation, output, diagnostics);
            else
                Compiler.GetDiagnostics(compilation, diagnostics);

            SourceDiagnostic diagnostic = diagnostics.Single(diagnostic => diagnostic.Code == "CS0246");
            Assert.Multiple(() =>
            {
                Assert.That(diagnostic.Document!.Name, Is.EqualTo("Template.pug"));
                Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(7, 34)));
            });
        }

        [Test]
        public static void GetDiagnostics_ShouldKeepUnmappedDiagnosticsWithoutTemplateLocation([Values] bool noSourceLocation)
        {
            CSharpCompilation compilation = CreateCompilation(noSourceLocation ? string.Empty : "public class BrokenType { public MissingType Field; }");
            if (noSourceLocation)
                compilation = compilation.WithOptions(compilation.Options.WithOutputKind(OutputKind.ConsoleApplication));
            DiagnosticBag diagnostics = new();

            Compiler.GetDiagnostics(compilation, diagnostics);

            SourceDiagnostic diagnostic = diagnostics.Single(diagnostic => diagnostic.Code == (noSourceLocation ? "CS5001" : "CS0246"));
            Assert.Multiple(() =>
            {
                Assert.That(diagnostic.Document, Is.Null);
                Assert.That(diagnostic.Location, Is.Null);
            });
        }

        [Test]
        public static void CreateCompilation_ShouldEnforceSelectedLanguageVersion()
        {
            DiagnosticBag diagnostics = new();

            Compiler.GetDiagnostics(CreateCompilation(c_targetTypeNew, new CSharpParseOptions(LanguageVersion.CSharp8)), diagnostics);

            Assert.That(diagnostics, Has.Some.Property(nameof(SourceDiagnostic.Code)).EqualTo("CS8400"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void TryEmit_ShouldAcceptSupportedLanguageFeature(bool explicitVersion)
        {
            CSharpCompilation compilation = CreateCompilation(c_targetTypeNew, explicitVersion ? new CSharpParseOptions(LanguageVersion.CSharp9) : null);
            using MemoryStream output = new();
            DiagnosticBag diagnostics = new();

            bool success = Compiler.TryEmit(compilation, output, diagnostics);

            Assert.That(success, Is.True);
            Assert.That(Assembly.Load(output.ToArray()).GetExportedTypes().Single().GetMethod("Create")!.Invoke(null, null), Is.EqualTo("xxx"));
        }
    }
}