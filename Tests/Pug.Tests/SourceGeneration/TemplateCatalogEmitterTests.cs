/********************************************************************************
* TemplateCatalogEmitterTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.SourceGeneration.Tests
{
    using TestUtilities;

    [TestFixture]
    internal sealed class TemplateCatalogEmitterTests
    {
        #region Private
        private static void AssertCode(string fixture, CompilationUnitSyntax source)
        {
            string
                actual = source.NormalizeWhitespace().ToFullString().NormalizeLineEndings(),
                expected = File
                    .ReadAllText
                    (
                        Path.Combine(Environment.CurrentDirectory, "SourceGeneration", "CSharpFiles", $"{fixture}.txt")
                    )
                    .NormalizeLineEndings()
                    .TrimEnd('\n');

            Assert.That(actual, Is.EqualTo(expected));
        }
        #endregion

        [Test]
        public void Emit_ShouldCreatePublicPartialCatalogWithReadOnlyDelegate()
        {
            CompilationUnitSyntax result = TemplateCatalogEmitter.Emit("Page", ParseTypeName("global::Example.PageData"), "Template_Page");

            AssertCode(nameof(Emit_ShouldCreatePublicPartialCatalogWithReadOnlyDelegate), result);
        }

        [Test]
        public void Emit_ShouldUseRequestedMemberAndImplementationNames()
        {
            CompilationUnitSyntax result = TemplateCatalogEmitter.Emit("Order_123", ParseTypeName("global::Example.PageData"), "Template_Order456");

            AssertCode(nameof(Emit_ShouldUseRequestedMemberAndImplementationNames), result);
        }

        [Test]
        public void Emit_ShouldPreserveNestedGenericDataType()
        {
            CompilationUnitSyntax result = TemplateCatalogEmitter.Emit
            (
                "Page",
                ParseTypeName("global::Example.Container<int>.PageData<string[]>"),
                "Template_Page"
            );

            AssertCode(nameof(Emit_ShouldPreserveNestedGenericDataType), result);
        }

        [Test]
        public void Emit_ShouldPreserveNullableValueDataType()
        {
            CompilationUnitSyntax result = TemplateCatalogEmitter.Emit("Page", ParseTypeName("int?"), "Template_Page");

            AssertCode(nameof(Emit_ShouldPreserveNullableValueDataType), result);
        }
    }
}
