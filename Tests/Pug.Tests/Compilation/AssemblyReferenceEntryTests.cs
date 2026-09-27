/********************************************************************************
* AssemblyReferenceEntryTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Reflection;
using System.Reflection.PortableExecutable;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal sealed class AssemblyReferenceEntryTests
    {
        private string _assemblyPath = null!;

        [SetUp]
        public void SetUp() => _assemblyPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".dll");

        [TearDown]
        public void TearDown() => File.Delete(_assemblyPath);

        [Test]
        public void Constructor_PathShouldReadAssemblyIdentity()
        {
            Assembly assembly = typeof(AssemblyReferenceEntryTests).Assembly;
            AssemblyReferenceEntry entry = new(assembly.Location);

            Assert.That(entry.Name.FullName, Is.EqualTo(assembly.FullName));
        }

        [Test]
        public void Reference_ShouldDeferReadingMetadataUntilFirstAccess()
        {
            File.Copy(typeof(AssemblyReferenceEntryTests).Assembly.Location, _assemblyPath);
            AssemblyReferenceEntry entry = new(_assemblyPath);

            File.Delete(_assemblyPath);

            Assert.Throws<FileNotFoundException>(() => _ = entry.Reference);
        }

        [Test]
        public void Reference_ShouldReuseMetadataSnapshot()
        {
            AssemblyReferenceEntry entry = new(typeof(AssemblyReferenceEntryTests).Assembly.Location);

            Assert.That(entry.Reference, Is.SameAs(entry.Reference));
        }

        [Test]
        public void Constructor_PathShouldRejectCorruptMetadata()
        {
            byte[] image = File.ReadAllBytes(typeof(AssemblyReferenceEntryTests).Assembly.Location);

            using (PEReader reader = new(new MemoryStream(image, writable: false)))
                image[reader.PEHeaders.MetadataStartOffset] = 0;
            
            File.WriteAllBytes(_assemblyPath, image);

            Assert.Throws<BadImageFormatException>(() => _ = new AssemblyReferenceEntry(_assemblyPath));
        }
    }
}
