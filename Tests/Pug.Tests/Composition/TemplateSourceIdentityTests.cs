/********************************************************************************
* TemplateSourceIdentityTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    [TestFixture]
    internal sealed class TemplateSourceIdentityTests
    {
        [Test]
        public static void Constructor_ShouldNormalizeRelativePathsAndParentSegments()
        {
            TemplateSourceIdentity identity = new(Path.Combine("Templates", "Parts", "..", "Page.pug"));

            Assert.That(identity.FilePath, Is.EqualTo(Path.GetFullPath(Path.Combine("Templates", "Page.pug"))));
        }

        [Test]
        public static void Equals_EquivalentPathsShouldHaveEqualHashCodes()
        {
            TemplateSourceIdentity
                relative = new(Path.Combine("Templates", ".", "Page.pug")),
                absolute = new(Path.GetFullPath(Path.Combine("Templates", "Page.pug")));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(relative.Equals(absolute), Is.True);
                    Assert.That(relative.Equals((object) absolute), Is.True);
                    Assert.That(relative.GetHashCode(), Is.EqualTo(absolute.GetHashCode()));
                }
            );
        }

        [Test]
        public static void Equals_ShouldUsePlatformPathCaseRules()
        {
            TemplateSourceIdentity
                lower = new("page.pug"),
                upper = new("PAGE.PUG");
            bool caseInsensitive = Path.DirectorySeparatorChar == '\\';

            Assert.That(lower.Equals(upper), Is.EqualTo(caseInsensitive));
            if (caseInsensitive)
                Assert.That(lower.GetHashCode(), Is.EqualTo(upper.GetHashCode()));
        }

        [Test]
        public static void Equals_DifferentPathsShouldNotMatch()
        {
            TemplateSourceIdentity identity = new("Page.pug");

            Assert.That(identity.Equals(new TemplateSourceIdentity("Other.pug")), Is.False);
        }

        [TestCase(null)]
        [TestCase("")]
        public static void Constructor_WithoutPathShouldHaveNoFileIdentity(string? path)
        {
            TemplateSourceIdentity identity = new(path);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(identity.FilePath, Is.Null);
                    Assert.That(identity.GetHashCode(), Is.Zero);
                    Assert.That(identity.Equals(new TemplateSourceIdentity(path)), Is.False);
                    Assert.That(identity.Equals(new TemplateSourceIdentity("Page.pug")), Is.False);
                    Assert.That(new TemplateSourceIdentity("Page.pug").Equals(identity), Is.False);
                }
            );
        }

        [TestCase(null)]
        [TestCase("Page.pug")]
        public static void Equals_UnrelatedObjectsShouldNotMatch(object? other)
        {
            TemplateSourceIdentity identity = new("Page.pug");

            Assert.That(identity.Equals(other), Is.False);
        }
    }
}
