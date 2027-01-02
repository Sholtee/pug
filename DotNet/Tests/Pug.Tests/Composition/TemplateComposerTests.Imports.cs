/********************************************************************************
* TemplateComposerTests.Imports.cs                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Moq;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using CodeAnalysis;
    using Lexer;

    internal sealed partial class TemplateComposerTests
    {
        [Test]
        public static void Compose_ShouldNormalizeUsingsWithoutDuplicates()
        {
            ComposedTemplate template = ComposeFixture("Includes", "DistinctUsings");
            IReadOnlyList<Token> tokens = template.Tokens!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings.Select(static import => import.NormalizedName), Is.EquivalentTo((string[]) ["System.Text", "System.Collections.Generic", "System.IO"]));
                    Assert.That(tokens.Any(static token => token is UsingToken), Is.False);
                }
            );
        }

        // The same layout or included fragment contributes its own imports to both entries.
        [TestCase("extends")]
        [TestCase("include")]
        public static void Compose_ShouldKeepEntryImportsSeparateWhenReusingSources(string directive)
        {
            SourceDocument shared = Document("Shared.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(shared))
                .Returns
                (
                    () => new StringReader("using System . Text\np Shared")
                );

            CompositionContext context = new(sourceFactory.Object, CSharpParseOptions.Latest);
            ComposedTemplate
                first = ComposeEntry("First.pug", $"using system.text\n{directive} Shared.pug"),
                second = ComposeEntry("Second.pug", $"{directive} Shared.pug");

            Assert.That(first.Usings.Select(static import => import.NormalizedName), Is.EquivalentTo((string[]) ["system.text", "System.Text"]));
            Assert.That(second.Usings.Select(static import => import.NormalizedName), Is.EqualTo((string[]) ["System.Text"]));
            sourceFactory.Verify(factory => factory(shared), Times.Once);

            ComposedTemplate ComposeEntry(string name, string text)
            {
                using StringReader reader = new(text);
                return TemplateComposer.Compose
                (
                    context,
                    new CompositionRequest
                    (
                        new TemplateReference
                        (
                            Document(name)
                        ),
                        new DiagnosticBag(),
                        reader
                    )
                );
            }
        }

        [TestCase("if", "System.IO", "System.Text")]
        [TestCase("doctype html", "System.IO")]
        [TestCase("extends Child.pug", "System.IO")]
        public static void Compose_ShouldCollectImportsOnlyFromUsableIncludes(string body, params string[] expected)
        {
            SourceDocument child = Document("Child.pug");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(child))
                .Returns
                (
                    () => new StringReader($"using System.Text\n{body}")
                );

            ComposedTemplate result = ComposeText
            (
                "using System.IO\ninclude Child.pug",
                Document("Entry.pug"),
                sourceFactory.Object
            );

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Usings.Select(static import => import.NormalizedName), Is.EquivalentTo(expected));
        }

        [TestCase("Extends", "PreambleAndUsings", TestName = "Compose_ShouldCollectUsingsSeparatedBySilentComments")]
        [TestCase("Extends", "RenderedCommentPreamble", TestName = "Compose_ShouldStopCollectingUsingsAfterRenderedComment")]
        [TestCase("Includes", "WhitespaceSeparatedUsings", TestName = "Compose_ShouldCollectUsingsSeparatedByWhitespace")]
        [TestCase("Mixed", "IncludedExtends", TestName = "Compose_ShouldCollectUsingsAcrossIncludedInheritance")]
        public static void Compose_ShouldExtractPhysicalPreamble(string category, string fixture)
        {
            ComposedTemplate template = ComposeFixture(category, fixture);

            Assert.That(TokenWriter.Stringify(template.Tokens!), Is.EqualTo(ReadExpected(category, fixture, "Expected.pug")));
            Assert.That
            (
                template.Usings.Select(static import => import.NormalizedName),
                Is.EquivalentTo
                (
                    File.ReadAllLines
                    (
                        Path.Combine
                        (
                            FixtureDirectory(category, fixture),
                            "Expected.Usings.txt"
                        )
                    )
                )
            );
        }
    }
}
