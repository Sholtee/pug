/********************************************************************************
* CompilerTests.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Exceptions;

    [TestFixture]
    internal static class CompilerTests
    {
        #region Private
        private static Assembly Compile(string source, CSharpParseOptions? parseOptions = null, CancellationToken cancellationToken = default)
        {
            using MemoryStream output = new();
 
            Compiler.Emit
            (
                CSharpSyntaxTree
                    // Parse with Latest so the selected version is checked independently during emission.
                    .ParseText(source, new CSharpParseOptions(LanguageVersion.Latest), cancellationToken: CancellationToken.None)
                    .GetCompilationUnitRoot(CancellationToken.None),
                $"Pug.Generated.{Guid.NewGuid():N}",
                new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences,
                parseOptions,
                output,
                cancellationToken
            );

            return Assembly.Load(output.ToArray());
        }
        #endregion

        [Test]
        public static void Emit_ShouldCompileAnAssembly()
        {
            Assembly assembly = Compile("public sealed class GeneratedType { }");

            Assert.That(assembly.GetExportedTypes().Single().Name, Is.EqualTo("GeneratedType"));
        }

        [Test]
        public static void Emit_CanceledTokenShouldStopCompilation()
        {
            CancellationToken cancellationToken = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => Compile("public sealed class GeneratedType { }", cancellationToken: cancellationToken)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static void Emit_ShouldReportStructuredCompilationErrors()
        {
            CompilationException exception = Assert.Throws<CompilationException>(() => Compile("public sealed class BrokenType {"))!;

            Assert.Multiple(() =>
            {
                Assert.That(exception.Message, Is.EqualTo("Compilation failed."));
                Assert.That(exception.Errors, Has.Some.Property(nameof(Diagnostic.Id)).EqualTo("CS1513"));
                Assert.That(exception.Errors, Is.All.Property(nameof(Diagnostic.Severity)).EqualTo(DiagnosticSeverity.Error));
            });
        }

        private const string c_targetTypeNew = "public static class GeneratedType { public static string Create() => new('x', 3); }";

        [Test]
        public static void Emit_ShouldFailOnUnsupportedLanguageFeature()
        {
            CompilationException exception = Assert.Throws<CompilationException>
            (
                () => Compile(c_targetTypeNew, new CSharpParseOptions(LanguageVersion.CSharp8))
            )!;

            Assert.That(exception.Errors, Has.Some.Property(nameof(Diagnostic.Id)).EqualTo("CS8400"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Emit_ShouldAcceptSupportedLanguageFeature(bool explicitVersion)
        {
            Assembly assembly = Compile
            (
                c_targetTypeNew,
                explicitVersion ? new CSharpParseOptions(LanguageVersion.CSharp9) : null
            );

            Assert.That(assembly.GetExportedTypes().Single().GetMethod("Create")!.Invoke(null, null), Is.EqualTo("xxx"));
        }
    }
}
