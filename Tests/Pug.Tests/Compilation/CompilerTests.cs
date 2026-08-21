/********************************************************************************
* CompilerTests.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Internals;

    [TestFixture]
    internal static class CompilerTests
    {
        private static Assembly Compile(string source)
        {
            using MemoryStream output = new();

            Compiler.Emit
            (
                CSharpSyntaxTree.ParseText(source).GetCompilationUnitRoot(),
                $"Pug.Generated.{Guid.NewGuid():N}",
                AssemblyReferenceList.CreateFrameworkProvided(),
                output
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
        public static void Emit_ShouldReportCompilationErrors()
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Compile("public sealed class BrokenType {"))!;

            Assert.Multiple(() =>
            {
                Assert.That(exception.Message, Does.StartWith("Compilation failed:"));
                Assert.That(exception.Message, Does.Contain("CS1513"));
            });
        }
    }
}
