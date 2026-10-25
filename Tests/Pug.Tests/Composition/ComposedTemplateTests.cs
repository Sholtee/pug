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
            SourceDiagnostic[] diagnostics = hasErrors ? [new("Lexing failed", SourceDiagnosticSeverity.Error)] : [];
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
            ComposedTemplate result = new(null, [], [new SourceDiagnostic("Composition failed", SourceDiagnosticSeverity.Error)], []);

            Assert.That(result.Tokens, Is.Null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public static void Usings_ShouldRetainCollectedNamespaces(bool completed)
        {
            Token[]? tokens = completed ? [new EosToken { SourceSpan = default }] : null;
            NameSyntax[] usings = [SyntaxFactory.ParseName("System"), SyntaxFactory.ParseName("System.Text")];
            SourceDiagnostic[] diagnostics = completed ? [] : [new SourceDiagnostic("Composition failed", SourceDiagnosticSeverity.Error)];
            ComposedTemplate result = new(tokens, usings, diagnostics, []);

            Assert.That(result.Usings, Is.SameAs(usings));
        }

        [TestCase(true)]
        [TestCase(false)]
        public static void Diagnostics_ShouldRetainDiscoveryOrder(bool completed)
        {
            Token[]? tokens = completed ? [new EosToken { SourceSpan = default }] : null;
            SourceDiagnostic
                first = new("First warning", SourceDiagnosticSeverity.Warning),
                second = new("Later diagnostic", completed ? SourceDiagnosticSeverity.Warning : SourceDiagnosticSeverity.Error);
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
            SourceDiagnostic[] diagnostics = completed ? [] : [new("Composition failed", SourceDiagnosticSeverity.Error)];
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
            ComposedTemplate result = new([new EosToken { SourceSpan = default }], [], [new SourceDiagnostic("Warning", SourceDiagnosticSeverity.Warning)], []);

            Assert.That(result.IsValid, Is.True);
        }

        [Test]
        public static void IsValid_AvailableTemplateWithErrorsShouldBeFalse()
        {
            ComposedTemplate result = new([new EosToken { SourceSpan = default }], [], [new SourceDiagnostic("Lexing failed", SourceDiagnosticSeverity.Error)], []);

            Assert.That(result.IsValid, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void IsValid_WithoutTokensShouldBeFalse(bool hasErrors)
        {
            SourceDiagnostic[] diagnostics = hasErrors ? [new("Composition failed", SourceDiagnosticSeverity.Error)] : [];
            ComposedTemplate result = new(null, [], diagnostics, []);

            Assert.That(result.IsValid, Is.False);
        }
    }
}
