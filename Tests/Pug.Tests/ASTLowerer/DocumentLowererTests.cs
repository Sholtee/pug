/********************************************************************************
* DocumentLowererTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;
using System.Threading.Tasks;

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
        private sealed class Data;

        [Test]
        public void Lower_ReflectionDataTypeShouldCreateRuntimeScaffolding()
        {
            CompilationContext compilationContext = CompilationContext.CreateDefault();
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(Data), compilationContext);

            CompilationUnitSyntax result = new DocumentLowerer().Lower
            (
                new Document([], new Block()),
                request,
                compilationContext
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
                    compilationContext.Types,
                    Does.Contain(typeof(Data))
                        .And.Contain(typeof(Stream))
                        .And.Contain(typeof(ValueTask))
                        .And.Contain(typeof(Options<>))
                        .And.Contain(typeof(HtmlWriter))
                );
            });
        }

        [Test]
        public void Lower_SourceGenerationDataTypeShouldCreateRuntimeScaffolding()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), "Pug.Tests.PageTemplate");

            CompilationUnitSyntax result = new DocumentLowerer().Lower
            (
                new Document([], new Block()),
                request
            );

            ParameterSyntax options = result.DescendantNodes().OfType<MethodDeclarationSyntax>().Single().ParameterList.Parameters[1];

            Assert.That
            (
                options.Type!.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::Pug.Options<PageData>")
            );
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
                        IdentifierName(node.Value)
                    )
                )
            );
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), "Pug.Tests.PageTemplate");
            Document document = new
            (
                [ParseName("System.Linq"), ParseName("System")],
                new Block(new DoctypeNode(default, "statement"))
            );

            CompilationUnitSyntax result = new DocumentLowerer(rules).Lower(document, request);

            AssertCode(nameof(Lower_ShouldCreateDocumentScaffoldingAndLowerBody), [result]);
        }
    }
}
