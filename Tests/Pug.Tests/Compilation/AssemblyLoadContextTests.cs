/********************************************************************************
* AssemblyLoadContextTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

#if NETCOREAPP
using RuntimeAssemblyLoadContext = System.Runtime.Loader.AssemblyLoadContext;
#endif

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal sealed class AssemblyLoadContextTests
    {
        #region Private
        private static MemoryStream CompileAssembly()
        {
            MemoryStream image = new();

            Compiler.Emit
            (
                CSharpSyntaxTree.ParseText("public sealed class GeneratedType { }").GetCompilationUnitRoot(),
                $"Pug.Generated.{Guid.NewGuid():N}",
                AssemblyReferenceList.CreateFrameworkProvided(),
                image
            );

            return image;
        }

#if NETCOREAPP
        // The data type comes from an assembly loaded into a custom context, so it cannot be supplied as a
        // compile-time generic argument.
        private static MethodInfo GetMethod(string name) => typeof(AssemblyLoadContext).GetMethods(BindingFlags.Public | BindingFlags.Static).Single
        (
            method => method.Name == name && method.GetParameters() is { Length: 1 }
        );
#endif
        #endregion

        [Test]
        public void Load_StreamShouldLoadAssemblyFromTheBeginning()
        {
            using MemoryStream image = CompileAssembly();
            image.Seek(0, SeekOrigin.End);

            Assembly assembly = AssemblyLoadContext.Load<AssemblyLoadContextTests>(image);

            Assert.That(assembly.GetExportedTypes().Single().Name, Is.EqualTo("GeneratedType"));
        }

        [Test]
        public void Find_NameShouldReturnMatchingAssembly()
        {
            Assembly expected = typeof(AssemblyLoadContextTests).Assembly;

            Assembly? actual = AssemblyLoadContext.Find<AssemblyLoadContextTests>(expected.GetName().Name!);

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public void Find_NameShouldReturnNullWhenAssemblyIsNotLoaded() =>
            Assert.That(AssemblyLoadContext.Find<AssemblyLoadContextTests>($"Missing.{Guid.NewGuid():N}"), Is.Null);

#if NETCOREAPP
        [Test]
        public void Load_StreamShouldUseDataAssemblyContext()
        {
            RuntimeAssemblyLoadContext context = new(nameof(Load_StreamShouldUseDataAssemblyContext), isCollectible: true);

            try
            {
                Assembly dataAssembly = context.LoadFromAssemblyPath(typeof(AssemblyLoadContextTests).Assembly.Location);
                Type dataType = dataAssembly.GetType(typeof(AssemblyLoadContextTests).FullName!, throwOnError: true)!;
                using MemoryStream image = CompileAssembly();

                Assembly assembly = (Assembly) GetMethod(nameof(AssemblyLoadContext.Load))
                    .MakeGenericMethod(dataType)
                    .Invoke(null, [image])!;

                Assert.That(RuntimeAssemblyLoadContext.GetLoadContext(assembly), Is.SameAs(context));
            }
            finally
            {
                context.Unload();
            }
        }

        [Test]
        public void Find_NameShouldUseDataAssemblyContext()
        {
            RuntimeAssemblyLoadContext context = new(nameof(Find_NameShouldUseDataAssemblyContext), isCollectible: true);

            try
            {
                Assembly dataAssembly = context.LoadFromAssemblyPath(typeof(AssemblyLoadContextTests).Assembly.Location);
                Type dataType = dataAssembly.GetType(typeof(AssemblyLoadContextTests).FullName!, throwOnError: true)!;

                Assembly? assembly = (Assembly?) GetMethod(nameof(AssemblyLoadContext.Find))
                    .MakeGenericMethod(dataType)
                    .Invoke(null, [dataAssembly.GetName().Name]);

                Assert.That(assembly, Is.SameAs(dataAssembly));
            }
            finally
            {
                context.Unload();
            }
        }
#endif
    }
}
