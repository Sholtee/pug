/********************************************************************************
* DocumentLowererTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Parser;
    using Runtime;

    [TestFixture]
    internal sealed class DocumentLowererTests : LowererTestsBase
    {
        private sealed class Data
        {
            public string Title { get; } = string.Empty;
        }

        [Test]
        public void Default_ShouldReturnSharedInstance() =>
            Assert.That(DocumentLowerer.Default, Is.SameAs(DocumentLowerer.Default));

        [Test]
        public void Lower_ReflectionDataTypeShouldCreateRuntimeScaffolding()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();
            LoweringRequest request = LoweringRequestFactory.CreateForRuntime(typeof(Data), null, dependencyCollector);

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower
            (
                new Document([], new Block(), null),
                request,
                dependencyCollector
            );

            ParameterSyntax options = result.DescendantNodes().OfType<MethodDeclarationSyntax>().Single().ParameterList.Parameters[1];

            Assert.Multiple(() =>
            {
                Assert.That
                (
                    options.Type!.NormalizeWhitespace().ToFullString(),
                    Is.EqualTo("global::Pug.Options<global::Pug.ASTLowerer.Tests.DocumentLowererTests.Data>")
                );
                Assert.That
                (
                    dependencyCollector.Types,
                    Does.Contain(typeof(Data))
                        .And.Contain(typeof(Stream))
                        .And.Contain(typeof(ValueTask))
                        .And.Contain(typeof(Options<>))
                        .And.Contain(typeof(HtmlWriter))
                        .And.Contain(typeof(Formatting))
                );
            });
        }

        [Test]
        public void Lower_SourceGenerationDataTypeShouldCreateRuntimeScaffolding()
        {
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower
            (
                new Document([], new Block(), null),
                request
            );

            ParameterSyntax options = result.DescendantNodes().OfType<MethodDeclarationSyntax>().Single().ParameterList.Parameters[1];

            Assert.That
            (
                options.Type!.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::Pug.Options<global::Pug.Tests.PageData>")
            );
        }

        [Test]
        public void Lower_AnonymousRuntimeTemplateShouldOmitTemplateSourceMetadata()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();
            LoweringRequest request = LoweringRequestFactory.CreateForRuntime(typeof(Data), null, dependencyCollector);

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower
            (
                new Document([], new Block(), null),
                request,
                dependencyCollector
            );
            string[] attributes =
            [
                .. result
                    .DescendantNodes()
                    .OfType<ClassDeclarationSyntax>()
                    .Single()
                    .AttributeLists
                    .SelectMany(static list => list.Attributes)
                    .Select(static attribute => attribute.Name.ToString())
            ];

            Assert.Multiple(() =>
            {
                Assert.That(attributes, Does.Contain("global::System.CodeDom.Compiler.GeneratedCodeAttribute"));
                Assert.That(attributes, Does.Contain("global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute"));
                Assert.That(attributes, Does.Not.Contain("global::Pug.TemplateSourceAttribute"));
            });
        }

        [Test]
        public void Lower_RuntimeDataPropertiesShouldCreateLocals()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();
            LoweringRequest request = LoweringRequestFactory.CreateForRuntime(typeof(Data), null, dependencyCollector);
            Document document = new
            (
                [],
                new Block(),
                null
            );

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower(document, request, dependencyCollector);
            LocalDeclarationStatementSyntax propertyLocal = result
                .DescendantNodes()
                .OfType<MethodDeclarationSyntax>()
                .Single()
                .Body!
                .Statements
                .OfType<LocalDeclarationStatementSyntax>()
                .Skip(1)
                .Single();

            Assert.That
            (
                propertyLocal.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::System.String Title = __pug_options.Data.Title;")
            );
        }

        [Test]
        public void Lower_SourceGenerationDataPropertiesShouldCreateLocals()
        {
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
            Document document = new
            (
                [],
                new Block(),
                null
            );

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower(document, request);
            LocalDeclarationStatementSyntax propertyLocal = result
                .DescendantNodes()
                .OfType<MethodDeclarationSyntax>()
                .Single()
                .Body!
                .Statements
                .OfType<LocalDeclarationStatementSyntax>()
                .Skip(1)
                .Single();

            Assert.That
            (
                propertyLocal.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("string Title = __pug_options.Data.Title;")
            );
        }

        [Test]
        public void Lower_CustomInternalVariableNamePrefixShouldApplyToScaffolding()
        {
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration
            (
                SourceTypes.PageData,
                "Views/Page.pug",
                new CodeGenerationOptions
                {
                    InternalVariableNamePrefix = "_custom_"
                }
            );

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower
            (
                new Document([], new Block(), null),
                request
            );
            MethodDeclarationSyntax renderMethod = result.DescendantNodes().OfType<MethodDeclarationSyntax>().Single();
            LocalDeclarationStatementSyntax htmlWriter = renderMethod.Body!.Statements.OfType<LocalDeclarationStatementSyntax>().First();
            LocalDeclarationStatementSyntax propertyLocal = renderMethod.Body.Statements.OfType<LocalDeclarationStatementSyntax>().Skip(1).Single();

            Assert.Multiple(() =>
            {
                Assert.That(renderMethod.ParameterList.Parameters[0].Identifier.ValueText, Is.EqualTo("_custom_output"));
                Assert.That(renderMethod.ParameterList.Parameters[1].Identifier.ValueText, Is.EqualTo("_custom_options"));
                Assert.That(htmlWriter.Declaration.Variables.Single().Identifier.ValueText, Is.EqualTo("_custom_htmlWriter"));
                Assert.That(propertyLocal.NormalizeWhitespace().ToFullString(), Is.EqualTo("string Title = _custom_options.Data.Title;"));
            });
        }

        [Test]
        public void Lower_ShouldCreateDocumentScaffoldingAndLowerBody()
        {
            LoweringRuleSet rules = new LoweringRuleSet().Register<DoctypeNode>
            (
                static (node, _, output) => output.Add
                (
                    ExpressionStatement
                    (
                        IdentifierName(node.Type.Name)
                    )
                )
            );
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
            DocType docType = DocType.Parse("statement");
            Document document = new
            (
                [ParseName("System.Linq"), ParseName("System")],
                new Block(new DoctypeNode(default, docType)),
                docType
            );

            CompilationUnitSyntax result = new DocumentLowerer(rules).Lower(document, request);

            AssertCode(nameof(Lower_ShouldCreateDocumentScaffoldingAndLowerBody), [result]);
        }

        [Test]
        public void Lower_ShouldPassDocumentModeToContext()
        {
            DocumentMode? actual = null;
            LoweringRuleSet rules = new LoweringRuleSet().Register<DoctypeNode>
            (
                (_, context, _) => actual = context.DocumentMode
            );
            Document document = new
            (
                [],
                new Block(new DoctypeNode(default, DocType.Xml)),
                DocType.Xml
            );

            _ = new DocumentLowerer(rules).Lower
            (
                document,
                LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug")
            );

            Assert.That(actual, Is.EqualTo(DocumentMode.Xml));
        }
    }
}
