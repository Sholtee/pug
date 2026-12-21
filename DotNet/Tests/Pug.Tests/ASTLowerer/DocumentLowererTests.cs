/********************************************************************************
* DocumentLowererTests.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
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
    using CodeAnalysis;
    using Compilation;
    using Parser;
    using Runtime;
    using TestUtilities;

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

            ParameterSyntax renderRequest = DocumentLowerer
                .Default
                .Lower
                (
                    new Document([], Block.Empty, null),
                    LoweringRequest.CreateForRuntime(typeof(Data), null, dependencyCollector),
                    dependencyCollector
                )
                .DescendantNodes()
                .OfType<MethodDeclarationSyntax>()
                .Single()
                .ParameterList.Parameters[0];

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

            _ = DocumentLowerer.Default.Lower
            (
                new Document([], Block.Empty, null),
                LoweringRequest.CreateForRuntime(typeof(object), null, dependencyCollector),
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
            ParameterSyntax renderRequest = DocumentLowerer
                .Default
                .Lower
                (
                    new Document([], new Block(), null),
                    LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug")
                )
                .DescendantNodes()
                .OfType<MethodDeclarationSyntax>()
                .Single()
                .ParameterList.Parameters[0];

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

            string[] attributes =
            [
                .. DocumentLowerer
                    .Default
                    .Lower
                    (
                        new Document([], new Block(), null),
                        LoweringRequest.CreateForRuntime(typeof(Data), null, dependencyCollector),
                        dependencyCollector
                    )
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

            LocalDeclarationStatementSyntax propertyLocal = DocumentLowerer
                .Default
                .Lower
                (
                    new Document([], new Block(), null),
                    LoweringRequest.CreateForRuntime(typeof(Data), null, dependencyCollector),
                    dependencyCollector
                )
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
                Is.EqualTo("var Title = __pug_request.Model.Title;")
            );
        }

        [Test]
        public void Lower_SourceGenerationDataPropertiesShouldCreateLocals()
        {
            LocalDeclarationStatementSyntax propertyLocal = DocumentLowerer
                .Default
                .Lower
                (
                    new Document([], new Block(), null),
                    LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug")
                )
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
                Is.EqualTo("var Title = __pug_request.Model.Title;")
            );
        }

        [Test]
        public void TryLower_UnsupportedModelPropertyShouldReportLoweringError()
        {
            DependencyCollector dependencies = new
            (
                new AssemblyReferenceProvider()
            );
            DiagnosticBag diagnostics = [];

            bool success = DocumentLowerer.Default.TryLower
            (
                new Document([], Block.Empty, null),
                LoweringRequest.CreateForRuntime(typeof(ReadOnlyMemory<char>), null, dependencies),
                diagnostics,
                dependencies,
                out CompilationUnitSyntax? unit
            );
            Diagnostic error = diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(success, Is.False);
                    Assert.That(unit, Is.Null);
                    Assert.That(error.Code, Is.EqualTo("PUG026"));
                    Assert.That(error.Origin, Is.EqualTo(DiagnosticOrigin.Lowering));
                    Assert.That(error.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                }
            );
        }

        [Test]
        public void Lower_DataPropertiesShouldUseTheirReceiverTypes()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug") with
            {
                DataProperties = new Dictionary<string, DataProperty>
                {
                    ["Title"] = new DataProperty
                    (
                        ParseTypeName("string"),
                        ParseTypeName("global::Example.BaseData<string>"),
                        DataPropertyFlags.None
                    ),
                    ["Count"] = new DataProperty
                    (
                        ParseTypeName("int"),
                        null,
                        DataPropertyFlags.None
                    )
                }
            };

            IEnumerable<LocalDeclarationStatementSyntax> propertyLocals = DocumentLowerer
                .Default
                .Lower
                (
                    new Document([], Block.Empty, null),
                    request
                )
                .DescendantNodes()
                .OfType<MethodDeclarationSyntax>()
                .Single()
                .Body!
                .Statements
                .OfType<LocalDeclarationStatementSyntax>()
                .Where
                (
                    local => request.DataProperties.ContainsKey(local.Declaration.Variables.Single().Identifier.ValueText)
                );

            AssertCode(nameof(Lower_DataPropertiesShouldUseTheirReceiverTypes), propertyLocals);
        }

        [Test]
        public void Lower_CustomInternalVariableNamePrefixShouldApplyToScaffolding()
        {
            MethodDeclarationSyntax renderMethod = DocumentLowerer
                .Default
                .Lower
                (
                    new Document([], new Block(), null),
                    LoweringRequest.CreateForSourceGeneration
                    (
                        SourceTypes.PageData,
                        "Views/Page.pug",
                        new CodeGenerationOptions
                        {
                            InternalVariableNamePrefix = "_custom_"
                        }
                    )
                )
                .DescendantNodes()
                .OfType<MethodDeclarationSyntax>()
                .Single();

            LocalDeclarationStatementSyntax
                htmlWriter = renderMethod
                    .Body!
                    .Statements
                    .OfType<LocalDeclarationStatementSyntax>()
                    .Single(static local => local.UsingKeyword.RawKind != 0),
                propertyLocal = renderMethod
                    .Body
                    .Statements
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
                Assert.That(propertyLocal.NormalizeWhitespace().ToFullString(), Is.EqualTo("var Title = _custom_request.Model.Title;"));
            });
        }

        [Test]
        public void Lower_ShouldCreateDocumentScaffoldingAndLowerBody()
        {
            Document document = new
            (
                [ParseName("System"), ParseName("System.Linq")],
                new Block(new DoctypeNode(default, DocType.Html)),
                DocType.Html
            );

            AssertCode
            (
                nameof(Lower_ShouldCreateDocumentScaffoldingAndLowerBody),
                [
                    DocumentLowerer.Default.Lower
                    (
                        document,
                        LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug")
                    )
                ]
            );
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
