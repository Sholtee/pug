/********************************************************************************
* TemplateComposerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Moq;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using CodeAnalysis;
    using Compilation;
    using Lexer;
    using TestUtilities;

    [TestFixture]
    internal sealed partial class TemplateComposerTests
    {
        #region Private
        /// <summary>
        /// Eagerly composes supplied text with the caller's document and source provider.
        /// </summary>
        private static ComposedTemplate ComposeText(string text, SourceDocument? document, Func<SourceDocument, TextReader> sourceFactory)
        {
            using StringReader reader = new(text);
            return TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(document),
                    new DiagnosticBag()
                )
                {
                    SourceReader = reader
                }
            );
        }

        private static TemplateReference Source(string filePath) => new
        (
            new SourceDocument
            (
                Path.GetFileName(filePath),
                Path.GetFullPath(filePath)
            )
        );

        private static string PugFilesDirectory => Path.Combine(Environment.CurrentDirectory, "Composition", "PugFiles");

        private static string TemplateComposerPugFilesDirectory => Path.Combine(PugFilesDirectory, "TemplateComposer");

        private static string FixtureDirectory(string category, string fixture) => Path.Combine(TemplateComposerPugFilesDirectory, category, fixture);

        private static string FixtureFile(string category, string fixture, string fileName) => Path.Combine(FixtureDirectory(category, fixture), fileName);

        /// <summary>
        /// Returns the validated composition of a physical fixture.
        /// </summary>
        private static ComposedTemplate ComposeFixture(string category, string fixture)
        {
            ComposedTemplate template = TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source
                    (
                        FixtureFile(category, fixture, "Entry.pug")
                    ),
                    new DiagnosticBag()
                )
            );
            Assert.That(template.IsValid, Is.True, string.Join("\n", template.Diagnostics.Select(static diagnostic => diagnostic.Message)));
            return template;
        }

        private static string ReadExpected(string category, string fixture, string fileName) =>
            File.ReadAllText(FixtureFile(category, fixture, fileName)).NormalizeLineEndings();

        private static SourceDocument Document(string name) => new
        (
            name,
            Path.GetFullPath
            (
                Path.Combine("CompositionCache", name)
            )
        );

        private static string WriteTokens(ComposedTemplate template) => TokenWriter.Stringify(template.Tokens!).TrimEnd('\n');
        #endregion

        [Test]
        public static void Compose_ShouldEndWithSingleEndOfSourceToken()
        {
            string entryFilePath = FixtureFile("Includes", "EntryEnd", "Entry.pug");
            ComposedTemplate template = TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    Source(entryFilePath),
                    new DiagnosticBag()
                )
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Tokens![template.Tokens!.Count - 1], Is.TypeOf<EosToken>());
                    Assert.That(template.Tokens!.Count(static token => token is EosToken), Is.EqualTo(1));
                }
            );
        }

        [Test]
        public static void Compose_ShouldScopeDiagnosticsToCurrentCall([Values] bool suppliedReader, [Values] bool invalidSource)
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            Diagnostic previous = new("TEST001", "Previous error", DiagnosticSeverity.Error);
            DiagnosticBag diagnostics = [previous];
            string source = invalidSource ? "block content\n  p Content" : "p Content";
            using StringReader reader = new(source);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(document)).Returns(() => new StringReader(source));

            CompositionRequest request = new
            (
                new TemplateReference(document),
                diagnostics
            )
            {
                SourceReader = suppliedReader ? reader : null
            };
            ComposedTemplate result = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                request
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.EqualTo(!invalidSource));
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(invalidSource ? 1 : 0));
                    Assert.That(diagnostics, Is.EqualTo(new[] { previous }.Concat(result.Diagnostics)));
                }
            );
            sourceFactory.Verify(factory => factory(document), suppliedReader ? Times.Never() : Times.Once());
            sourceFactory.VerifyNoOtherCalls();
        }
    }
}
