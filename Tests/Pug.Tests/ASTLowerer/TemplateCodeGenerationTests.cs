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

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Composition;
    using Exceptions;
    using Parser;

    [TestFixture]
    internal sealed class TemplateCodeGenerationTests : LowererTestsBase
    {
        #region Private
        private static Document ParseTemplate(string name)
        {
            try
            {
                ComposedTemplate reader = TemplateComposer.Compose(Path.Combine(Environment.CurrentDirectory, "ASTLowerer", "PugFiles", $"{name}.pug"));
                return new Parser(reader).Parse();
            }
            catch (SourceException exception)
            {
                SourceDiagnostic diagnostic = exception.Diagnostics[0];
                TestContext.WriteLine($"{diagnostic.Document?.Name} ({diagnostic.Location}): {diagnostic.Message}");
                throw;
            }
        }

        private static CompilationUnitSyntax LowerRuntimeTemplate(string name, CompilationContext context, bool requiresSerializableOutput)
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(TemplateData), $"Views/{name}.pug", context, requiresSerializableOutput);
            return new DocumentLowerer().Lower(ParseTemplate(name), request, context);
        }

        private static SyntaxTree CreateSyntaxTree(CompilationUnitSyntax unit) => CSharpSyntaxTree.ParseText
        (
            unit.ToFullString(),
            new CSharpParseOptions(LanguageVersion.Latest)
        );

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
        public void Lower_RuntimeTemplateShouldMatchCompleteCSharpSnapshot(string name)
        {
            CompilationUnitSyntax unit = LowerRuntimeTemplate(name, CompilationContext.CreateDefault(), requiresSerializableOutput: true);

            AssertCode(name, [unit], normalize: false, ignoreTrailingWhitespace: true);
        }

        [TestCase("Catalog")]
        [TestCase("Article")]
        [TestCase("Composed")]
        [TestCase("MergedUsings")]
        [TestCase("InternalNames")]
        public void Lower_RuntimeTemplateShouldCompileWithCollectedReferences(string name)
        {
            CompilationContext context = CompilationContext.CreateDefault();
            CompilationUnitSyntax unit = LowerRuntimeTemplate(name, context, requiresSerializableOutput: false);

            AssertCompiles
            (
                CSharpCompilation.Create
                (
                    $"Pug.Generated.{name}",
                    [CSharpSyntaxTree.Create(unit, new CSharpParseOptions(LanguageVersion.Latest))],
                    context.References,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                )
            );
        }

        [TestCase("Catalog")]
        [TestCase("Article")]
        [TestCase("Composed")]
        [TestCase("MergedUsings")]
        [TestCase("InternalNames")]
        public void Lower_SourceTemplateShouldCompileInConsumingCompilation(string name)
        {
            CompilationContext references = CompilationContext.CreateDefault();
            references.AddType(typeof(Options<>));

            CSharpCompilation compilation = CSharpCompilation.Create
            (
                $"Pug.Generated.{name}",
                [
                    CSharpSyntaxTree.ParseText
                    (
                        File.ReadAllText(Path.Combine(Environment.CurrentDirectory, "ASTLowerer", "TemplateData.cs")),
                        new CSharpParseOptions(LanguageVersion.Latest)
                    )
                ],
                references.References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            );
            INamedTypeSymbol dataType = compilation.GetTypeByMetadataName(typeof(TemplateData).FullName!)!;
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(dataType, $"Views/{name}.pug");
            CompilationUnitSyntax unit = new DocumentLowerer().Lower(ParseTemplate(name), request);

            AssertCompiles(compilation.AddSyntaxTrees(CreateSyntaxTree(unit)));
        }
    }
}
