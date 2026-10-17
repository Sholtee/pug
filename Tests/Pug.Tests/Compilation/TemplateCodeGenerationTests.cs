/********************************************************************************
* TemplateCodeGenerationTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using ASTLowerer;
    using Composition;
    using Exceptions;
    using Parser;
    using TestUtilities;

    [TestFixture]
    internal sealed class TemplateCodeGenerationTests() : CodeTestsBase("ASTLowerer")
    {
        #region Private
        private static Document ParseTemplate(string name)
        {
            try
            {
                CompositionResult composition = TemplateComposer.Compose
                (
                    Path.Combine(Environment.CurrentDirectory, "ASTLowerer", "PugFiles", $"{name}.pug"),
                    CompilationOptions.Default.SourceFactory
                );
                return Parser.Parse(composition);
            }
            catch (SourceException exception)
            {
                SourceDiagnostic diagnostic = exception.Diagnostics[0];
                TestContext.WriteLine($"{diagnostic.Document?.Name} ({diagnostic.Location}): {diagnostic.Message}");
                throw;
            }
        }

        private static CompilationUnitSyntax LowerRuntimeTemplate(string name, DependencyCollector dependencyCollector, bool requiresSerializableOutput) => DocumentLowerer.Default.Lower
        (
            ParseTemplate(name),
            LoweringRequest.CreateForRuntime
            (
                typeof(TemplateData),
                $"Views/{name}.pug",
                dependencyCollector,
                requiresSerializableOutput
            ),
            dependencyCollector
        );

        private static void AssertSourceTemplateCompiles(string name, LanguageVersion languageVersion)
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());
            dependencyCollector.AddType(typeof(RenderingOptions<>));

            CSharpCompilation compilation = CSharpCompilation.Create
            (
                $"Pug.Generated.{name}",
                [
                    CSharpSyntaxTree.ParseText
                    (
                        File.ReadAllText(Path.Combine(Environment.CurrentDirectory, "Compilation", "TemplateData.cs")),
                        new CSharpParseOptions(languageVersion)
                    )
                ],
                dependencyCollector.MetadataReferences,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            );

            CompilationUnitSyntax unit = DocumentLowerer.Default.Lower
            (
                ParseTemplate(name),
                LoweringRequest.CreateForSourceGeneration
                (
                    compilation.GetTypeByMetadataName(typeof(TemplateData).FullName!)!,
                    $"Views/{name}.pug"
                )
            );

            AssertCompiles
            (
                compilation.AddSyntaxTrees
                (
                    CSharpSyntaxTree.ParseText
                    (
                        unit.ToFullString(),
                        new CSharpParseOptions(languageVersion)
                    )
                )
            );
        }

        private static void AssertCompiles(CSharpCompilation compilation)
        {
            using MemoryStream assembly = new();
            EmitResult result = compilation.Emit(assembly);

            Assert.That
            (
                result.Success,
                Is.True,
                () => string.Join
                (
                    Environment.NewLine,
                    result.Diagnostics.Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)
                )
            );
        }
        #endregion

        [TestCase("Catalog")]
        [TestCase("Article")]
        [TestCase("Composed")]
        [TestCase("MergedUsings")]
        [TestCase("InternalNames")]
        public void RuntimeTemplate_ShouldCompileWithCollectedReferences(string name)
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());
            CompilationUnitSyntax unit = LowerRuntimeTemplate(name, dependencyCollector, requiresSerializableOutput: false);

            AssertCompiles
            (
                CSharpCompilation.Create
                (
                    $"Pug.Generated.{name}",
                    [CSharpSyntaxTree.Create(unit, new CSharpParseOptions(LanguageVersion.Latest))],
                    dependencyCollector.MetadataReferences,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                )
            );
        }

        [TestCase("Catalog")]
        [TestCase("Article")]
        [TestCase("Composed")]
        [TestCase("MergedUsings")]
        [TestCase("InternalNames")]
        public void SourceTemplate_ShouldCompileInConsumingCompilation(string name) => AssertSourceTemplateCompiles(name, LanguageVersion.Latest);

        [TestCase("Catalog")]
        [TestCase("Article")]
        [TestCase("Composed")]
        [TestCase("MergedUsings")]
        [TestCase("InternalNames")]
        public void SourceTemplate_ShouldCompileWithMinimumLanguageVersion(string name) => AssertSourceTemplateCompiles(name, LanguageVersion.CSharp8);
    }
}
