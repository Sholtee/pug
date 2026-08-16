/********************************************************************************
* TemplateSourceIdentityTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class TemplateSourceIdentityTests
    {
        [Test]
        public static void Equals_ShouldCompareNormalizedFilePaths()
        {
            string filePath = Path.Combine("templates", "entry.pug");
            TemplateSourceIdentity
                identity = new(filePath),
                equivalent = new(Path.GetFullPath(filePath)),
                different = new(Path.Combine("templates", "other.pug"));
            int
                identityHashCode = identity.GetHashCode(),
                equivalentHashCode = equivalent.GetHashCode();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(identity.Equals(identity), Is.True);
                    Assert.That(identity.Equals(equivalent), Is.True);
                    Assert.That(identity.Equals(different), Is.False);
                    Assert.That(identity.Equals(null), Is.False);
                    Assert.That(identityHashCode, Is.EqualTo(equivalentHashCode));
                }
            );
        }

        [Test]
        public static void Equals_ShouldKeepAnonymousIdentitiesDistinct()
        {
            TemplateSourceIdentity
                identity = new(filePath: null),
                other = new(filePath: null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(identity.Equals(identity), Is.True);
                    Assert.That(identity.Equals(other), Is.False);
                    Assert.That(identity.Equals(null), Is.False);
                }
            );
        }

        [Test]
        public static void Equals_ShouldRejectDifferentRuntimeType()
        {
            TemplateSourceIdentity identity = new(filePath: null);

            Assert.That(identity.Equals(new object()), Is.False);
        }
    }
}
