/********************************************************************************
* SourcePathIdentityTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    [TestFixture]
    internal sealed class SourcePathIdentityTests
    {
        [Test]
        public static void Constructor_ShouldNormalizeRelativePathsAndParentSegments()
        {
            SourcePathIdentity identity = new(Path.Combine("Templates", "Parts", "..", "Page.pug"));

            Assert.That(identity.FilePath, Is.EqualTo(Path.GetFullPath(Path.Combine("Templates", "Page.pug"))));
        }

        [Test]
        public static void Equals_EquivalentPathsShouldHaveEqualHashCodes()
        {
            SourcePathIdentity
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
            SourcePathIdentity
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
            SourcePathIdentity identity = new("Page.pug");

            Assert.That(identity.Equals(new SourcePathIdentity("Other.pug")), Is.False);
        }

        [TestCase(null)]
        [TestCase("")]
        public static void Equals_ShouldMatchDefaultIdentityForMissingPaths(string? path)
        {
            SourcePathIdentity identity = new(path), empty = default;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(identity.FilePath, Is.Null);
                    Assert.That(identity.Equals(empty), Is.True);
                    Assert.That(empty.Equals(identity), Is.True);
                    Assert.That(identity.Equals((object) empty), Is.True);
                    Assert.That(identity.GetHashCode(), Is.EqualTo(empty.GetHashCode()));
                }
            );
        }

        [TestCase(null)]
        [TestCase("")]
        public static void Equals_ShouldDistinguishMissingAndPhysicalPaths(string? path)
        {
            SourcePathIdentity missing = new(path), physical = new("Page.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(missing.Equals(physical), Is.False);
                    Assert.That(physical.Equals(missing), Is.False);
                }
            );
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Page.pug")]
        public static void Equals_ShouldBeReflexive(string? path)
        {
            SourcePathIdentity identity = new(path);

            Assert.That(identity.Equals(identity), Is.True);
        }

        [TestCase(null)]
        [TestCase("Page.pug")]
        public static void Equals_UnrelatedObjectsShouldNotMatch(object? other)
        {
            SourcePathIdentity identity = new("Page.pug");

            Assert.That(identity.Equals(other), Is.False);
        }
    }
}
