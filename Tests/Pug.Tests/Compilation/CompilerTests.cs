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
        private static Assembly Compile(string source, CancellationToken cancellationToken = default)
        {
            using MemoryStream output = new();

            Compiler.Emit
            (
                CSharpSyntaxTree
                    .ParseText(source, cancellationToken: CancellationToken.None)
                    .GetCompilationUnitRoot(CancellationToken.None),
                $"Pug.Generated.{Guid.NewGuid():N}",
                new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences,
                null,
                output,
                cancellationToken
            );

            return Assembly.Load(output.ToArray());
        }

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
                () => Compile("public sealed class GeneratedType { }", cancellationToken)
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
    }
}
