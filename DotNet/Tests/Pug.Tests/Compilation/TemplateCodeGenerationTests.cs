/********************************************************************************
* TemplateCodeGenerationTests.cs                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Emit;
using NUnit.Framework;

using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.Compilation.Tests
{
    using CodeAnalysis;
    using ASTLowerer;
    using Composition;
    using Parser;
    using TestUtilities;

    [TestFixture]
    internal sealed class TemplateCodeGenerationTests() : CodeTestsBase("Compilation")
    {
        #region Private
        private static Document ParseTemplate(string name)
        {
            DiagnosticBag diagnostics = new();
            ComposedTemplate composition = TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference
                    (
                        new SourceDocument
                        (
                            Path.GetFileName
                            (
                                Path.Combine(Environment.CurrentDirectory, "Compilation", "PugFiles", $"{name}.pug")
                            ),
                            Path.GetFullPath
                            (
                                Path.Combine(Environment.CurrentDirectory, "Compilation", "PugFiles", $"{name}.pug")
                            )
                        )
                    ),
                    diagnostics
                )
            );
            Assert.That(Parser.TryParse(composition, diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);
            return document!;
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

        private static (CSharpCompilation Compilation, CompilationUnitSyntax Unit) LowerSourceTemplate(string name, CSharpParseOptions parseOptions)
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());
            dependencyCollector.AddType(typeof(RenderRequest<>));

            CSharpCompilation compilation = CSharpCompilation.Create
            (
                $"Pug.Generated.{name}",
                [
                    CSharpSyntaxTree.ParseText
                    (
                        File.ReadAllText(Path.Combine(Environment.CurrentDirectory, "Compilation", "TemplateData.cs")),
                        parseOptions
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
                    $"Views/{name}.pug",
                    languageVersion: parseOptions.LanguageVersion
                )
            );

            return (compilation, unit);
        }

        private static void AssertSourceTemplateCompiles(string name, LanguageVersion languageVersion)
        {
            CSharpParseOptions parseOptions = new(languageVersion);
            (CSharpCompilation compilation, CompilationUnitSyntax unit) = LowerSourceTemplate(name, parseOptions);

            AssertCompiles
            (
                compilation.AddSyntaxTrees
                (
                    CSharpSyntaxTree.ParseText
                    (
                        unit.ToFullString(),
                        parseOptions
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
                    result.Diagnostics.Where(static diagnostic => diagnostic.Severity is RoslynDiagnosticSeverity.Error)
                )
            );
        }
        #endregion

        [TestCase("Catalog")]
        [TestCase("Article")]
        [TestCase("Composed")]
        [TestCase("MergedUsings")]
        public void RuntimeTemplate_ShouldMatchGeneratedSource(string name)
        {
            DependencyCollector dependencyCollector = new
            (
                new AssemblyReferenceProvider()
            );
            CompilationUnitSyntax unit = LowerRuntimeTemplate(name, dependencyCollector, requiresSerializableOutput: true);

            AssertCode(name, [unit], normalize: false, ignoreTrailingWhitespace: true);
        }

        [TestCase("Catalog")]
        [TestCase("Article")]
        [TestCase("Composed")]
        [TestCase("MergedUsings")]
        public void SourceTemplate_ShouldMatchGeneratedSource(string name)
        {
            CompilationUnitSyntax unit = LowerSourceTemplate(name, CSharpParseOptions.Latest).Unit;

            AssertCode(name, [unit], normalize: false, ignoreTrailingWhitespace: true);
        }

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
