/********************************************************************************
* DefaultAssemblyLoaderTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal sealed class DefaultAssemblyLoaderTests
    {
        #region Private
        private static readonly IAssemblyLoader s_defaultLoader = CompilationOptions.Default.AssemblyLoader;

        private static MemoryStream CompileAssembly()
        {
            MemoryStream image = new();
            CSharpCompilation compilation = Compiler.CreateCompilation
            (
                CSharpSyntaxTree.ParseText("public sealed class GeneratedType { }").GetCompilationUnitRoot(),
                $"Pug.Generated.{Guid.NewGuid():N}",
                new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences,
                null
            );
            Assert.That(Compiler.TryEmit(compilation, image, new DiagnosticBag()), Is.True);
            return image;
        }
        #endregion

        [Test]
        public void Resolve_LoadedAssemblyShouldReturnSameInstance([Values] bool ignoreCase)
        {
            Assembly expected = typeof(DefaultAssemblyLoaderTests).Assembly;
            AssemblyName name = new(ignoreCase ? expected.FullName!.ToUpperInvariant() : expected.FullName!);

            Assembly actual = s_defaultLoader.Resolve(typeof(object).Assembly, name);

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public void Resolve_SimpleNameShouldResolveAssembly()
        {
            Assembly expected = typeof(object).Assembly;
            AssemblyName name = new(expected.GetName().Name!);

            Assembly actual = s_defaultLoader.Resolve(typeof(DefaultAssemblyLoaderTests).Assembly, name);

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public void Resolve_MissingAssemblyShouldThrowFileNotFoundException()
        {
            AssemblyName name = new($"Pug.Missing.{Guid.NewGuid():N}");

            Assert.Throws<FileNotFoundException>(() => s_defaultLoader.Resolve(typeof(DefaultAssemblyLoaderTests).Assembly, name));
        }

        [Test]
        public void Load_StreamShouldLoadAssemblyFromTheBeginning([Values] bool useBufferedStream)
        {
            using Stream image = useBufferedStream ? new BufferedStream(CompileAssembly()) : CompileAssembly();
            image.Seek(0, SeekOrigin.End);

            Assembly assembly = s_defaultLoader.Load(typeof(DefaultAssemblyLoaderTests).Assembly, image);

            Assert.That(assembly.GetExportedTypes().Single().Name, Is.EqualTo("GeneratedType"));
        }

        [Test]
        public void Load_StreamShouldLeaveSourceOpenAtTheEnd([Values] bool useBufferedStream)
        {
            using Stream image = useBufferedStream ? new BufferedStream(CompileAssembly()) : CompileAssembly();

            s_defaultLoader.Load(typeof(DefaultAssemblyLoaderTests).Assembly, image);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(image.CanRead, Is.True);
                    Assert.That(image.Position, Is.EqualTo(image.Length));
                }
            );
        }

        [TestCase(0, true)]
        [TestCase(16, true)]
        [TestCase(16, false)]
        public void Load_MemoryStreamSegmentShouldUseOnlyItsLogicalContents(int offset, bool publiclyVisible)
        {
            using MemoryStream compiledImage = CompileAssembly();
            byte[] bytes = new byte[compiledImage.Length + offset];
            using MemoryStream image = new(bytes, offset, (int) compiledImage.Length, writable: true, publiclyVisible: publiclyVisible);
            compiledImage.CopyTo(image);

            Assembly assembly = s_defaultLoader.Load(typeof(DefaultAssemblyLoaderTests).Assembly, image);

            Assert.That(assembly.GetExportedTypes().Single().Name, Is.EqualTo("GeneratedType"));
        }

        [Test]
        public void Load_TruncatedMemoryStreamShouldRejectAnIncompleteImage()
        {
            using MemoryStream compiledImage = CompileAssembly();
            byte[] bytes = compiledImage.ToArray();
            using MemoryStream image = new(bytes, 0, 1, writable: false, publiclyVisible: true);

            Assert.Throws<BadImageFormatException>(() => s_defaultLoader.Load(typeof(DefaultAssemblyLoaderTests).Assembly, image));
        }
    }
}
