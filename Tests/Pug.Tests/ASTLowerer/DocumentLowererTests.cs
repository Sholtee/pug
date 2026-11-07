/********************************************************************************
* DocumentLowererTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Moq;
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
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(Data), null, dependencyCollector);

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower
            (
                new Document([], Block.Empty, null),
                request,
                dependencyCollector
            );
            ParameterSyntax renderRequest = result.DescendantNodes().OfType<MethodDeclarationSyntax>().Single().ParameterList.Parameters[0];

            Assert.That
            (
                renderRequest.Type!.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::Pug.RenderRequest<global::Pug.ASTLowerer.Tests.DocumentLowererTests.Data>")
            );
        }

        [Test]
        public void Lower_ShouldCollectRuntimeScaffoldingDependencies()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(object), null, dependencyCollector);

            _ = DocumentLowerer.Default.Lower
            (
                new Document([], Block.Empty, null),
                request,
                dependencyCollector
            );

            Assert.That
            (
                dependencyCollector.Types,
                Does.Contain(typeof(CancellationToken))
                    .And.Contain(typeof(ValueTask))
                    .And.Contain(typeof(RenderRequest<>))
                    .And.Contain(typeof(RenderOptions))
                    .And.Contain(typeof(HtmlWriter))
                    .And.Contain(typeof(Formatting))
            );
        }

        [Test]
        public void Lower_SourceGenerationDataTypeShouldCreateRuntimeScaffolding()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower
            (
                new Document([], new Block(), null),
                request
            );

            ParameterSyntax renderRequest = result.DescendantNodes().OfType<MethodDeclarationSyntax>().Single().ParameterList.Parameters[0];

            Assert.That
            (
                renderRequest.Type!.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::Pug.RenderRequest<global::Pug.Tests.PageData>")
            );
        }

        [Test]
        public void Lower_AnonymousRuntimeTemplateShouldOmitTemplateSourceMetadata()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(Data), null, dependencyCollector);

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

            Assert.That(attributes, Does.Not.Contain("global::Pug.TemplateSourceAttribute"));
        }

        [Test]
        public void Lower_RuntimeDataPropertiesShouldCreateLocals()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(Data), null, dependencyCollector);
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
                .Single
                (
                    static local => local.Declaration.Variables.Single().Identifier.ValueText == "Title"
                );

            Assert.That
            (
                propertyLocal.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::System.String Title = __pug_request.Model.Title;")
            );
        }

        [Test]
        public void Lower_SourceGenerationDataPropertiesShouldCreateLocals()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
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
                .Single
                (
                    static local => local.Declaration.Variables.Single().Identifier.ValueText == "Title"
                );

            Assert.That
            (
                propertyLocal.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("string Title = __pug_request.Model.Title;")
            );
        }

        [Test]
        public void Lower_CustomInternalVariableNamePrefixShouldApplyToScaffolding()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration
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
            LocalDeclarationStatementSyntax htmlWriter = renderMethod.Body!.Statements.OfType<LocalDeclarationStatementSyntax>().Single(static local => local.UsingKeyword.RawKind != 0);
            LocalDeclarationStatementSyntax propertyLocal = renderMethod.Body.Statements
                .OfType<LocalDeclarationStatementSyntax>()
                .Single
                (
                    static local => local.Declaration.Variables.Single().Identifier.ValueText == "Title"
                );

            Assert.Multiple(() =>
            {
                Assert.That(renderMethod.ParameterList.Parameters[0].Identifier.ValueText, Is.EqualTo("_custom_request"));
                Assert.That(renderMethod.ToFullString(), Does.Contain("\"_custom_request.Output\""));
                Assert.That(renderMethod.ToFullString(), Does.Contain("\"_custom_request.Model\""));
                Assert.That(renderMethod.ParameterList.Parameters[1].Identifier.ValueText, Is.EqualTo("_custom_options"));
                Assert.That(htmlWriter.Declaration.Variables.Single().Identifier.ValueText, Is.EqualTo("_custom_htmlWriter"));
                Assert.That(propertyLocal.NormalizeWhitespace().ToFullString(), Is.EqualTo("string Title = _custom_request.Model.Title;"));
            });
        }

        [Test]
        public void Lower_ShouldCreateDocumentScaffoldingAndLowerBody()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");
            Document document = new
            (
                [ParseName("System"), ParseName("System.Linq")],
                new Block(new DoctypeNode(default, DocType.Html)),
                DocType.Html
            );

            CompilationUnitSyntax result = DocumentLowerer.Default.Lower(document, request);

            AssertCode(nameof(Lower_ShouldCreateDocumentScaffoldingAndLowerBody), [result]);
        }

        [Test]
        public void Lower_ShouldPassDocumentModeToContext()
        {
            Mock<LowerNodeDelegate<DoctypeNode>> lower = new();
            LoweringRuleSet rules = new LoweringRuleSet()
                .Register(lower.Object);
            Document document = new
            (
                [],
                new Block(new DoctypeNode(default, DocType.Xml)),
                DocType.Xml
            );

            _ = new DocumentLowerer(rules).Lower
            (
                document,
                LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug")
            );

            lower.Verify
            (
                rule => rule
                (
                    It.IsAny<DoctypeNode>(),
                    It.Is<LoweringContext>(context => context.DocumentMode == DocumentMode.Xml),
                    It.IsAny<IList<StatementSyntax>>()
                ),
                Times.Once
            );
        }
    }
}
