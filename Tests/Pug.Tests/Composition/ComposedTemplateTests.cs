/********************************************************************************
* ComposedTemplateTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class ComposedTemplateTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public static void Tokens_ShouldRetainAvailableStream(bool hasErrors)
        {
            Token[] tokens = [new EosToken { SourceSpan = default }];
            Diagnostic[] diagnostics = hasErrors ? [new("TEST001", "Lexing failed", DiagnosticSeverity.Error)] : [];
            ComposedTemplate result = new(tokens, [], diagnostics, []);

            Assert.That(result.Tokens, Is.SameAs(tokens));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void DeclaredDoctype_ShouldRetainSuppliedDeclaration(bool available)
        {
            DoctypeToken declaration = new() { SourceSpan = default, Value = "xml" };
            ComposedTemplate result = new(available ? [declaration] : null, [], [], [], declaration);

            Assert.That(result.DeclaredDoctype, Is.SameAs(declaration));
        }

        [Test]
        public static void DeclaredDoctype_ShouldDefaultToUnknown()
        {
            ComposedTemplate result = new([new EosToken { SourceSpan = default }], [], [], []);

            Assert.That(result.DeclaredDoctype, Is.Null);
        }

        [Test]
        public static void Tokens_FailedCompositionShouldBeNull()
        {
            ComposedTemplate result = new(null, [], [new Diagnostic("TEST001", "Composition failed", DiagnosticSeverity.Error)], []);

            Assert.That(result.Tokens, Is.Null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public static void Usings_ShouldRetainCollectedNamespaces(bool completed)
        {
            Token[]? tokens = completed ? [new EosToken { SourceSpan = default }] : null;
            NameSyntax[] usings = [SyntaxFactory.ParseName("System"), SyntaxFactory.ParseName("System.Text")];
            Diagnostic[] diagnostics = completed ? [] : [new Diagnostic("TEST001", "Composition failed", DiagnosticSeverity.Error)];
            ComposedTemplate result = new(tokens, usings, diagnostics, []);

            Assert.That(result.Usings, Is.SameAs(usings));
        }

        [TestCase(true)]
        [TestCase(false)]
        public static void Diagnostics_ShouldRetainDiscoveryOrder(bool completed)
        {
            Token[]? tokens = completed ? [new EosToken { SourceSpan = default }] : null;
            Diagnostic
                first = new("TEST001", "First warning", DiagnosticSeverity.Warning),
                second = new("TEST001", "Later diagnostic", completed ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error);
            ComposedTemplate result = new(tokens, [], [first, second], []);

            Assert.That(result.Diagnostics, Is.EqualTo(new[] { first, second }));
        }

        [Test]
        public static void Diagnostics_WithoutDiagnosticsShouldBeEmpty()
        {
            ComposedTemplate result = new([new EosToken { SourceSpan = default }], [], [], []);

            Assert.That(result.Diagnostics, Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public static void Dependencies_ShouldRetainEncounteredSources(bool completed)
        {
            Token[]? tokens = completed ? [new EosToken { SourceSpan = default }] : null;
            Diagnostic[] diagnostics = completed ? [] : [new("TEST001", "Composition failed", DiagnosticSeverity.Error)];
            TemplateReference[] dependencies =
            [
                new TemplateReference(new SourceDocument("Entry.pug", "Entry.pug")),
                new TemplateReference(new SourceDocument("Partial.pug", "Partial.pug"))
            ];
            ComposedTemplate result = new(tokens, [], diagnostics, dependencies);

            Assert.That(result.Dependencies, Is.SameAs(dependencies));
        }

        [Test]
        public static void IsValid_CompletedTemplateShouldBeTrue()
        {
            ComposedTemplate result = new([new EosToken { SourceSpan = default }], [], [], []);

            Assert.That(result.IsValid, Is.True);
        }

        [Test]
        public static void IsValid_CompletedTemplateWithWarningsShouldBeTrue()
        {
            ComposedTemplate result = new([new EosToken { SourceSpan = default }], [], [new Diagnostic("TEST001", "Warning", DiagnosticSeverity.Warning)], []);

            Assert.That(result.IsValid, Is.True);
        }

        [Test]
        public static void IsValid_AvailableTemplateWithErrorsShouldBeFalse()
        {
            ComposedTemplate result = new([new EosToken { SourceSpan = default }], [], [new Diagnostic("TEST001", "Lexing failed", DiagnosticSeverity.Error)], []);

            Assert.That(result.IsValid, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void IsValid_WithoutTokensShouldBeFalse(bool hasErrors)
        {
            Diagnostic[] diagnostics = hasErrors ? [new("TEST001", "Composition failed", DiagnosticSeverity.Error)] : [];
            ComposedTemplate result = new(null, [], diagnostics, []);

            Assert.That(result.IsValid, Is.False);
        }
    }
}
