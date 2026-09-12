/********************************************************************************
* ReferenceAssembliesTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Reflection.PortableExecutable;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal static class ReferenceAssembliesTests
    {
        [Test]
        public static void FrameworkProvided_ShouldContainExistingAssemblies()
        {
            Assert.That(ReferenceAssemblies.FrameworkProvided, Is.Not.Empty);
            Assert.That(ReferenceAssemblies.FrameworkProvided, Has.All.Matches<string>(File.Exists));
        }

        [Test]
        public static void RuntimeProvided_ShouldContainExistingAssemblies()
        {
            Assert.That(ReferenceAssemblies.RuntimeProvided, Is.Not.Empty);
            Assert.That(ReferenceAssemblies.RuntimeProvided, Has.All.Matches<string>(File.Exists));
        }

        [Test]
        public static void IsManagedAssembly_ShouldRejectCorruptMetadata()
        {
            string path = Path.GetTempFileName();

            try
            {
                byte[] image = File.ReadAllBytes(typeof(ReferenceAssemblies).Assembly.Location);
                using (PEReader reader = new(new MemoryStream(image, writable: false)))
                    image[reader.PEHeaders.MetadataStartOffset] = 0;

                File.WriteAllBytes(path, image);

                Assert.That
                (
                    ReferenceAssemblies.IsManagedAssembly(path),
                    Is.False
                );
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public static void GetReferencePackAssemblies_MalformedDescriptionShouldReturnNull() => Assert.That
        (
            ReferenceAssemblies.GetReferencePackAssemblies(".NET"),
            Is.Null
        );

        [Test]
        public static void GetDotNetReferencePackAssemblies_NoMatchingPackShouldReturnNull() => Assert.That
        (
            ReferenceAssemblies.GetDotNetReferencePackAssemblies("net", new Version(99, 99)),
            Is.Null
        );

        [Test]
        public static void GetNetFrameworkReferenceAssemblies_MissingVersionShouldReturnNull() => Assert.That
        (
            ReferenceAssemblies.GetNetFrameworkReferenceAssemblies(new Version(99, 99)),
            Is.Null
        );
    }
}
