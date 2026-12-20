/********************************************************************************
* DiagnosticExtensionsTests.cs                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Immutable;
using System.Globalization;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.CodeAnalysis.Tests
{
    [TestFixture]
    internal sealed class DiagnosticExtensionsTests
    {
        [Test]
        public static void WithLocation_ShouldReplaceLocationAndPreserveDiagnostic()
        {
            Location
                originalLocation = Location.Create("original.cs", new TextSpan(), new LinePositionSpan()),
                replacementLocation = Location.Create("replacement.cs", new TextSpan(), new LinePositionSpan()),
                additionalLocation = Location.Create("additional.cs", new TextSpan(), new LinePositionSpan());
            ImmutableDictionary<string, string?> properties = ImmutableDictionary<string, string?>.Empty.Add("Key", "Value");
            RoslynDiagnostic original = RoslynDiagnostic.Create
            (
                "TEST001",
                "Tests",
                "Message",
                RoslynDiagnosticSeverity.Warning,
                RoslynDiagnosticSeverity.Info,
                true,
                2,
                true,
                "Title",
                "Description",
                "https://example.test/help",
                originalLocation,
                [additionalLocation],
                ["Tag"],
                properties
            );

            RoslynDiagnostic actual = original.WithLocation(replacementLocation);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(actual, Is.Not.SameAs(original));
                    Assert.That(original.Location, Is.EqualTo(originalLocation));
                    Assert.That(actual.Location, Is.EqualTo(replacementLocation));
                    Assert.That(actual.Id, Is.EqualTo(original.Id));
                    Assert.That(actual.Descriptor.Category, Is.EqualTo(original.Descriptor.Category));
                    Assert.That(actual.GetMessage(CultureInfo.InvariantCulture), Is.EqualTo(original.GetMessage(CultureInfo.InvariantCulture)));
                    Assert.That(actual.Severity, Is.EqualTo(original.Severity));
                    Assert.That(actual.DefaultSeverity, Is.EqualTo(original.DefaultSeverity));
                    Assert.That(actual.Descriptor.IsEnabledByDefault, Is.EqualTo(original.Descriptor.IsEnabledByDefault));
                    Assert.That(actual.WarningLevel, Is.EqualTo(original.WarningLevel));
                    Assert.That(actual.IsSuppressed, Is.EqualTo(original.IsSuppressed));
                    Assert.That(actual.Descriptor.Title.ToString(CultureInfo.InvariantCulture), Is.EqualTo(original.Descriptor.Title.ToString(CultureInfo.InvariantCulture)));
                    Assert.That(actual.Descriptor.Description.ToString(CultureInfo.InvariantCulture), Is.EqualTo(original.Descriptor.Description.ToString(CultureInfo.InvariantCulture)));
                    Assert.That(actual.Descriptor.HelpLinkUri, Is.EqualTo(original.Descriptor.HelpLinkUri));
                    Assert.That(actual.AdditionalLocations, Is.EqualTo(original.AdditionalLocations));
                    Assert.That(actual.Descriptor.CustomTags, Is.EqualTo(original.Descriptor.CustomTags));
                    Assert.That(actual.Properties, Is.EqualTo(original.Properties));
                }
            );
        }
    }
}
