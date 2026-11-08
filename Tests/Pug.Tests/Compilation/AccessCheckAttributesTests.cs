/********************************************************************************
* AccessCheckAttributesTests.cs                                                 *
*                                                                               *
* Author: OpenAI Codex                                                          *
********************************************************************************/
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    [TestFixture]
    internal sealed class AccessCheckAttributesTests() : CodeTestsBase("Compilation")
    {
        [TestCase(LanguageVersion.CSharp8)]
        [TestCase(LanguageVersion.CSharp9)]
        [TestCase(LanguageVersion.Default)]
        [TestCase(LanguageVersion.Latest)]
        [TestCase(LanguageVersion.LatestMajor)]
        [TestCase(LanguageVersion.Preview)]
        public void AddTo_ShouldKeepAttributeDefinitionWithGrantsInOneAdditionalTree(LanguageVersion languageVersion)
        {
            CSharpParseOptions parseOptions = new(languageVersion);

            CSharpCompilation
                original = Compiler.CreateCompilation
                (
                    CSharpSyntaxTree.ParseText("public sealed class Template {}", parseOptions).GetCompilationUnitRoot(),
                    "AccessCheckTests",
                    new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences,
                    parseOptions
                ),
                result = AccessCheckAttributes.AddTo
                (
                    original,
                    ["First.Reference", "Second.Reference"],
                    parseOptions
                );

            SyntaxTree accessTree = result.SyntaxTrees.Last();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        result.GetDiagnostics().Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error),
                        Is.Empty
                    );
                    AssertCode
                    (
                        nameof(AddTo_ShouldKeepAttributeDefinitionWithGrantsInOneAdditionalTree),
                        [accessTree.GetRoot()]
                    );
                }
            );
        }
    }
}
