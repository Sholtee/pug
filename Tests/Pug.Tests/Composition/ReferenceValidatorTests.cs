/********************************************************************************
* ReferenceValidatorTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class ReferenceValidatorTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("Entry.pug")]
        public static void TryAddReference_ShouldTrackOnlyPhysicalDependencies(string? filePath)
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> dependencies = [];
            TemplateReference source = new
            (
                new SourceDocument("Entry.pug", filePath)
            );

            validator.TryAddReference(source, null, dependencies);

            Assert.That(dependencies, string.IsNullOrEmpty(filePath) ? Is.Empty : Is.EquivalentTo(new[] { source }));
        }

        [TestCase(null)]
        [TestCase("")]
        public static void TryAddReference_ShouldAcceptRepeatedPathlessSources(string? filePath)
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> dependencies = [];
            TemplateReference source = new
            (
                new SourceDocument("Entry.pug", filePath)
            );

            Assert.That(validator.TryAddReference(source, null, dependencies), Is.True);
            Assert.That(validator.TryAddReference(source, null, dependencies), Is.True);
            Assert.That(validator.TryAddReference(default, null, dependencies), Is.True);
            Assert.That(diagnostics, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void TryAddReference_CycleShouldReportItsChainAtTheClosingDirective(bool extends)
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> dependencies = [];
            TemplateReference
                entry = new(new SourceDocument("Entry.pug", "Entry.pug")),
                parent = new(new SourceDocument("Parent.pug", "Parent.pug")),
                child = new(new SourceDocument("Child.pug", "Child.pug")),
                repeated = new(new SourceDocument("ParentAlias.pug", "./Parent.pug"));
            SourceSpan span = new(child.Document, new SourceLocation(4, 3), new SourceLocation(4, 21));
            KeywordValueToken directive = extends
                ? new ExtendsToken { Value = "Parent.pug", SourceSpan = span }
                : new IncludeToken { Value = "Parent.pug", SourceSpan = span };

            validator.TryAddReference(entry, null, dependencies);
            validator.TryAddReference(parent, null, dependencies);
            validator.TryAddReference
            (
                new TemplateReference
                (
                    new SourceDocument("Inline")
                ),
                null,
                dependencies
            );
            validator.TryAddReference(child, null, dependencies);

            bool accepted = validator.TryAddReference(repeated, directive, dependencies);
            Diagnostic diagnostic = diagnostics.First();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(accepted, Is.False);
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
                    Assert.That(diagnostic.Message, Is.EqualTo("Circular template reference: Parent.pug -> Child.pug -> ParentAlias.pug"));
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG020"));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(diagnostic.Location, Is.EqualTo(span.Start));
                    Assert.That(diagnostic.Document, Is.SameAs(child.Document));
                }
            );
        }

        [Test]
        public static void TryAddReference_CycleShouldRetainDependencyInTheCurrentFragment()
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> entryDependencies = [], fragmentDependencies = [];
            TemplateReference entry = new(new SourceDocument("Entry.pug", "Entry.pug"));
            IncludeToken directive = new()
            {
                Value = "Entry.pug",
                SourceSpan = new SourceSpan(entry.Document, new SourceLocation(1, 1), new SourceLocation(1, 18))
            };

            validator.TryAddReference(entry, null, entryDependencies);

            validator.TryAddReference(entry, directive, fragmentDependencies);

            Assert.That(fragmentDependencies, Is.EquivalentTo(new[] { entry }));
        }

        [Test]
        public static void BeginScope_DisposalShouldAllowACompletedBranchToBeVisitedAgain()
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> dependencies = [];
            TemplateReference
                entry = new(new SourceDocument("Entry.pug", "Entry.pug")),
                child = new(new SourceDocument("Child.pug", "Child.pug")),
                layout = new(new SourceDocument("Layout.pug", "Layout.pug"));

            validator.TryAddReference(entry, null, dependencies);
            using (validator.BeginScope())
            {
                validator.TryAddReference(child, null, dependencies);
                validator.TryAddReference(layout, null, dependencies);
            }

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(validator.TryAddReference(child, null, dependencies), Is.True);
                    Assert.That(validator.TryAddReference(layout, null, dependencies), Is.True);
                }
            );
        }

        [Test]
        public static void TryAddReference_ShouldKeepCollectingCycleErrorsInTheSharedBag()
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> dependencies = [];
            TemplateReference
                entry = new(new SourceDocument("Entry.pug", "Entry.pug")),
                child = new(new SourceDocument("Child.pug", "Child.pug"));
            IncludeToken directive = new()
            {
                Value = "Entry.pug",
                SourceSpan = new SourceSpan(entry.Document, new SourceLocation(1, 1), new SourceLocation(1, 18))
            };

            validator.TryAddReference(entry, null, dependencies);
            validator.TryAddReference(entry, directive, dependencies);
            validator.TryAddReference(entry, directive, dependencies);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.ErrorCount, Is.EqualTo(2));
                    Assert.That(validator.TryAddReference(child, null, dependencies), Is.True);
                }
            );
        }

        [Test]
        public static void BeginScope_DisposalShouldPreserveTheEnclosingChain()
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> dependencies = [];
            TemplateReference
                entry = new(new SourceDocument("Entry.pug", "Entry.pug")),
                child = new(new SourceDocument("Child.pug", "Child.pug"));

            validator.TryAddReference(entry, null, dependencies);
            using (validator.BeginScope())
                validator.TryAddReference(child, null, dependencies);

            Assert.That(validator.CanReuseFragment(new ComposedTemplate(null, [], [], new[] { entry })), Is.False);
        }

        [Test]
        public static void BeginScope_ExceptionShouldRestoreReferencesWithoutDiscardingDependencies()
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> dependencies = [];
            TemplateReference entry = new(new SourceDocument("Entry.pug", "Entry.pug"));

            Assert.Throws<InvalidOperationException>
            (
                () =>
                {
                    using ReferenceValidator.Scope scope = validator.BeginScope();
                    validator.TryAddReference(entry, null, dependencies);
                    throw new InvalidOperationException();
                }
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(validator.CanReuseFragment(new ComposedTemplate(null, [], [], new[] { entry })), Is.True);
                    Assert.That(dependencies, Is.EquivalentTo(new[] { entry }));
                }
            );
        }

        [TestCase(false, false, true)]
        [TestCase(false, true, false)]
        [TestCase(true, false, true)]
        [TestCase(true, true, true)]
        public static void CanReuseFragment_ShouldRejectOnlyActiveTemplateDependencies(bool isLiteral, bool isActive, bool expected)
        {
            DiagnosticBag diagnostics = new();
            ReferenceValidator validator = new(diagnostics);
            HashSet<TemplateReference> dependencies = [];
            SourceDocument entry = new("Entry.pug", "Entry.pug");
            TemplateReference dependency = new(isActive ? entry : new SourceDocument("Other.pug", "Other.pug"), isLiteral);

            validator.TryAddReference(new TemplateReference(entry), null, dependencies);

            Assert.That(validator.CanReuseFragment(new ComposedTemplate(null, [], [], new[] { dependency })), Is.EqualTo(expected));
        }
    }
}
