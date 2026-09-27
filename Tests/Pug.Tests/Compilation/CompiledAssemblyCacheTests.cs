/********************************************************************************
* CompiledAssemblyCacheTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{

    [TestFixture]
    internal sealed class CompiledAssemblyCacheTests
    {
        #region Private
        private static readonly ICompiledAssemblyLoader s_defaultLoader = CompilationOptions.Default.AssemblyLoader;

        private static MemoryStream CompileAssembly()
        {
            MemoryStream image = new();

            Compiler.Emit
            (
                CSharpSyntaxTree.ParseText("public sealed class GeneratedType { }").GetCompilationUnitRoot(),
                $"Pug.Generated.{Guid.NewGuid():N}",
                new DependencyCollector(new AssemblyReferenceProvider()).MetadataReferences,
                image
            );

            return image;
        }

        private static Assembly GetOrAdd<TData>(string assemblyName, string typeName, Func<Assembly> factory) => CompiledAssemblyCache.GetOrAdd
        (
            new CompiledAssemblyRequest
            (
                typeof(TData).Assembly,
                s_defaultLoader,
                assemblyName,
                typeName,
                factory
            )
        );
        #endregion

        [Test]
        public void GetOrAdd_LoadedTypeShouldBypassFactory()
        {
            Assembly
                expected = typeof(CompiledAssemblyCacheTests).Assembly,
                actual = GetOrAdd<CompiledAssemblyCacheTests>
                (
                    $"Pug.Test.{Guid.NewGuid():N}",
                    typeof(CompiledAssemblyCacheTests).FullName!,
                    () => throw new InvalidOperationException()
                );

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public void GetOrAdd_CachedAssemblyShouldBypassFactory()
        {
            string
                assemblyName = $"Pug.Test.{Guid.NewGuid():N}",
                typeName = $"Missing.{Guid.NewGuid():N}";
            Assembly expected = typeof(CompiledAssemblyCacheTests).Assembly;

            _ = GetOrAdd<CompiledAssemblyCacheTests>(assemblyName, typeName, () => expected);

            Assembly actual = GetOrAdd<CompiledAssemblyCacheTests>
            (
                assemblyName,
                typeName,
                () => throw new InvalidOperationException()
            );

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public void GetOrAdd_FailedFactoryShouldPropagateOriginalException()
        {
            InvalidOperationException expected = new();

            InvalidOperationException? actual = Assert.Throws<InvalidOperationException>
            (
                () => GetOrAdd<CompiledAssemblyCacheTests>
                (
                    $"Pug.Test.{Guid.NewGuid():N}",
                    $"Missing.{Guid.NewGuid():N}",
                    () => throw expected
                )
            );

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public void GetOrAdd_FailedFactoryShouldAllowRetry()
        {
            string
                assemblyName = $"Pug.Test.{Guid.NewGuid():N}",
                typeName = $"Missing.{Guid.NewGuid():N}";
            Assembly expected = typeof(CompiledAssemblyCacheTests).Assembly;

            Assert.Throws<InvalidOperationException>
            (
                () => GetOrAdd<CompiledAssemblyCacheTests>
                (
                    assemblyName,
                    typeName,
                    () => throw new InvalidOperationException()
                )
            );

            Assembly actual = GetOrAdd<CompiledAssemblyCacheTests>(assemblyName, typeName, () => expected);

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public void GetOrAdd_ConcurrentCallsShouldInvokeFactoryOnce()
        {
            string
                assemblyName = $"Pug.Test.{Guid.NewGuid():N}",
                typeName = $"Missing.{Guid.NewGuid():N}";
            Assembly expected = typeof(CompiledAssemblyCacheTests).Assembly;
            int factoryCalls = 0;
            using CountdownEvent ready = new(2);
            using ManualResetEventSlim
                factoryStarted = new(false),
                finishFactory = new(false);

            Assembly GetOrAdd()
            {
                ready.Signal();
                return GetOrAdd<CompiledAssemblyCacheTests>
                (
                    assemblyName,
                    typeName,
                    () =>
                    {
                        Interlocked.Increment(ref factoryCalls);
                        factoryStarted.Set();
                        finishFactory.Wait();
                        return expected;
                    }
                );
            }

            Task<Assembly>[] callers = [Task.Run(GetOrAdd), Task.Run(GetOrAdd)];

            try
            {
                Assert.That(ready.Wait(TimeSpan.FromSeconds(10)), Is.True);
                Assert.That(factoryStarted.Wait(TimeSpan.FromSeconds(10)), Is.True);
            }
            finally
            {
                finishFactory.Set();
                Assert.That(Task.WaitAll(callers, TimeSpan.FromSeconds(10)), Is.True);
            }

            Assert.Multiple(() =>
            {
                Assert.That(factoryCalls, Is.EqualTo(1));
                Assert.That(callers.Select(caller => caller.Result), Is.All.SameAs(expected));
            });
        }

        [Test]
        public void GetOrAdd_UnrelatedNamesShouldNotWaitForEachOther()
        {
            Assembly expected = typeof(CompiledAssemblyCacheTests).Assembly;
            Task<Assembly>? unrelatedCaller = null;

            try
            {
                GetOrAdd<CompiledAssemblyCacheTests>
                (
                    $"Pug.Test.{Guid.NewGuid():N}",
                    $"Missing.{Guid.NewGuid():N}",
                    () =>
                    {
                        // The first factory waits for this unrelated call. If GetOrAdd held a cache-wide
                        // lock while invoking factories, this call would wait for that lock and deadlock.
                        unrelatedCaller = Task.Run
                        (
                            () => GetOrAdd<CompiledAssemblyCacheTests>
                            (
                                $"Pug.Test.{Guid.NewGuid():N}",
                                $"Missing.{Guid.NewGuid():N}",
                                () => expected
                            )
                        );
                        Assert.That(unrelatedCaller.Wait(TimeSpan.FromSeconds(10)), Is.True);
                        return expected;
                    }
                );

                Assert.That(unrelatedCaller?.Result, Is.SameAs(expected));
            }
            finally
            {
                if (unrelatedCaller is not null)
                    Assert.That(unrelatedCaller.Wait(TimeSpan.FromSeconds(10)), Is.True);
            }
        }

        [Test]
        public void Load_StreamShouldLoadAssemblyFromTheBeginning()
        {
            using MemoryStream image = CompileAssembly();
            image.Seek(0, SeekOrigin.End);

            Assembly assembly = s_defaultLoader.Load(typeof(CompiledAssemblyCacheTests).Assembly, image);

            Assert.That(assembly.GetExportedTypes().Single().Name, Is.EqualTo("GeneratedType"));
        }
    }
}
