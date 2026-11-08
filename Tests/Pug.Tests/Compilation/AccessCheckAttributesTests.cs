/********************************************************************************
* AccessCheckAttributesTests.cs                                                 *
*                                                                               *
* Author: OpenAI Codex                                                          *
********************************************************************************/
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal static class AccessCheckAttributesTests
    {
        [TestCase(LanguageVersion.CSharp8)]
        [TestCase(LanguageVersion.CSharp9)]
        [TestCase(LanguageVersion.Default)]
        [TestCase(LanguageVersion.Latest)]
        [TestCase(LanguageVersion.LatestMajor)]
        [TestCase(LanguageVersion.Preview)]
        public static void AddTo_ShouldKeepAttributeDefinitionWithGrantsInOneAdditionalTree(LanguageVersion languageVersion)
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
            ImmutableArray<AttributeData> grants = result.Assembly.GetAttributes();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        result.GetDiagnostics().Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error),
                        Is.Empty
                    );
                    Assert.That(result.SyntaxTrees.Length, Is.EqualTo(original.SyntaxTrees.Length + 1));
                    Assert.That(result.SyntaxTrees.First(), Is.SameAs(original.SyntaxTrees.Single()));
                    Assert.That(accessTree.Options, Is.EqualTo(parseOptions));
                    Assert.That
                    (
                        result.Assembly.GetTypeByMetadataName("System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute")!.DeclaringSyntaxReferences.Single().SyntaxTree,
                        Is.SameAs(accessTree)
                    );
                    Assert.That
                    (
                        grants.Select(grant => grant.ApplicationSyntaxReference!.SyntaxTree),
                        Is.All.SameAs(accessTree)
                    );
                    Assert.That
                    (
                        grants.Select(grant => grant.ConstructorArguments.Single().Value),
                        Is.EquivalentTo(new[] { "First.Reference", "Second.Reference" })
                    );
                }
            );
        }
    }
}
