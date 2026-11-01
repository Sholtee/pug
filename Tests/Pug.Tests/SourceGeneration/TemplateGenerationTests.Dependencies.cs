/********************************************************************************
* TemplateGenerationTests.Dependencies.cs                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.SourceGeneration.Tests
{
    using Properties;

    internal sealed partial class TemplateGenerationTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public static void Create_MissingOrUnreadableEntryShouldReportMissingInputAndTrackDependency(bool registered)
        {
            TemplateGeneration generation = CreateGeneration(registered ? [new MemoryAdditionalText("Views/Page.pug", null)] : []);

            AdditionalTemplateFiles files = new
            (
                registered ? [new MemoryAdditionalText("Views/Page.pug", null)] : [],
                Path.Combine(Path.GetTempPath(), "PugTests"),
                CancellationToken.None
            );

            AssertDiagnostic
            (
                generation,
                "PUG902",
                string.Format(Resources.Culture, Resources.SourceGenerator_MissingInput, "Views/Page.pug"),
                Location.None
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.IsLowered, Is.False);
                    Assert.That(generation.Template, Is.Null);
                    Assert.That(generation.FileFingerprints, Is.EqualTo(new[] { files.GetFingerprint("Views/Page.pug") }));
                    Assert.That(generation.Lower(CancellationToken.None), Is.SameAs(generation));
                }
            );
        }

        [Test]
        public static void Create_ShouldTrackEachRepeatedNestedDependencyOnce()
        {
            ImmutableArray<AdditionalText> inputs =
            [
                new MemoryAdditionalText("Views/Page.pug", "include Shared/Child.pug\ninclude Shared/Child.pug"),
                new MemoryAdditionalText("Views/Shared/Child.pug", "include Leaf.pug"),
                new MemoryAdditionalText("Views/Shared/Leaf.pug", "p leaf"),
                new MemoryAdditionalText("Views/Unused.pug", "p unused")
            ];
            AdditionalTemplateFiles files = new(inputs, Path.Combine(Path.GetTempPath(), "PugTests"), CancellationToken.None);
            string[] expected =
            [
                files.GetFingerprint("Views/Page.pug"),
                files.GetFingerprint("Views/Shared/Child.pug"),
                files.GetFingerprint("Views/Shared/Leaf.pug")
            ];

            TemplateGeneration generation = CreateGeneration(inputs);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.IsValid, Is.True);
                    Assert.That(generation.FileFingerprints, Is.EquivalentTo(expected));
                    Assert.That(generation.FileFingerprints, Is.Ordered.Using<string>(StringComparer.Ordinal));
                }
            );
        }

        [Test]
        public static void Create_ShouldTrackMissingNestedDependency()
        {
            TemplateGeneration generation = CreateGeneration
            (
                [
                    new MemoryAdditionalText("Views/Page.pug", "include Shared/Child.pug"),
                    new MemoryAdditionalText("Views/Shared/Child.pug", "include Leaf.pug")
                ]
            );

            RoslynDiagnostic diagnostic = AssertDiagnostic
            (
                generation,
                "PUG018",
                string.Format(Resources.Culture, Resources.TemplateTokenReader_IncludeSourceResolutionFailed, "Leaf.pug")
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Shared", "Child.pug")));
                    Assert.That(generation.FileFingerprints, Has.Count.EqualTo(3));
                    Assert.That(generation.FileFingerprints, Does.Contain(generation.TemplateFiles.GetFingerprint("Views/Shared/Leaf.pug")));
                }
            );
        }
    }
}

