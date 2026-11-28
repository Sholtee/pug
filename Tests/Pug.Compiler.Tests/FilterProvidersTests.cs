/********************************************************************************
* FilterProvidersTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Compiler.Tests
{
    using Properties;

    using static Pug.Tests.FilterProviderTypes;

    [TestFixture]
    [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "NUnit constructs the fixture.")]
    internal sealed class FilterProvidersTests
    {
        private const string c_assemblyName = "providers.dll";

        private Mock<Func<string, Assembly>> _loader = null!;

        [SetUp]
        public void SetUp()
        {
            _loader = new(MockBehavior.Strict);
            _loader
                .Setup
                (
                    load => load(It.IsAny<string>())
                )
                .Returns(typeof(UpperProvider).Assembly);
        }

        [Test]
        public void Load_ShouldPassTheFullAssemblyPathToTheLoader()
        {
            const string c_fileName = "filters,providers.dll";

            FilterProviders.Load([$"  ./{c_fileName}  ,  {typeof(UpperProvider).FullName}  "], _loader.Object);

            string expected = Path.Combine(Environment.CurrentDirectory, c_fileName);
            _loader.Verify
            (
                load => load(expected),
                Times.Once()
            );
        }

        [Test]
        public async Task Load_ShouldRegisterFiltersFromTheSelectedProviders()
        {
            IReadOnlyDictionary<string, AsyncFilterDelegate> filters = FilterProviders.Load
            (
                [
                    $"{c_assemblyName}, {typeof(UpperProvider).FullName!.ToUpperInvariant()}",
                    $"{c_assemblyName}, {typeof(IdentityProvider).FullName}"
                ],
                _loader.Object
            );

            FilterRequest request = new() { Content = "Mixed", Arguments = [] };
            Assert.That(await filters["upper"](request).ConfigureAwait(false), Is.EqualTo("MIXED"));
            Assert.That(await filters["identity"](request).ConfigureAwait(false), Is.EqualTo("Mixed"));
            Assert.That(filters.ContainsKey("UPPER"), Is.False);
        }

        [Test]
        public void Load_ShouldReuseTheAssemblyForEquivalentPaths()
        {
            FilterProviders.Load
            (
                [
                    $"{c_assemblyName}, {typeof(UpperProvider).FullName}",
                    $"./{c_assemblyName}, {typeof(IdentityProvider).FullName}"
                ],
                _loader.Object
            );

            _loader.Verify
            (
                load => load(It.IsAny<string>()),
                Times.Once()
            );
        }

        [Test]
        public void Load_ShouldRegisterTheSameTypeOnlyOnceAcrossAssemblyPaths()
        {
            IReadOnlyDictionary<string, AsyncFilterDelegate> filters = FilterProviders.Load
            (
                [
                    $"{c_assemblyName}, {typeof(UpperProvider).FullName}",
                    $"alias.dll, {typeof(UpperProvider).FullName}"
                ],
                _loader.Object
            );

            Assert.That(filters, Has.Count.EqualTo(1));

            _loader.Verify
            (
                load => load(It.IsAny<string>()),
                Times.Exactly(2)
            );
        }

        [TestCase("providers.dll")]
        [TestCase("   , Provider")]
        [TestCase("providers.dll,   ")]
        public void Load_ShouldRejectMalformedSpecificationsBeforeLoadingAnAssembly(string specification)
        {
            Assert.That
            (
                () => FilterProviders.Load([specification], _loader.Object),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(Resources.InvalidProviderSpecification)
            );
            _loader.VerifyNoOtherCalls();
        }

        [Test]
        public void Load_ShouldReportATypeMissingFromTheAssembly()
        {
            Assert.That
            (
                () => FilterProviders.Load([$"{c_assemblyName}, Missing.Provider"], _loader.Object),
                Throws.TypeOf<TypeLoadException>()
            );
        }

        [Test]
        public void Load_ShouldRejectDuplicateFilterNamesFromDifferentTypes()
        {
            Assert.That
            (
                () => FilterProviders.Load
                (
                    [
                        $"{c_assemblyName}, {typeof(UpperProvider).FullName}",
                        $"{c_assemblyName}, {typeof(DuplicateUpperProvider).FullName}"
                    ],
                    _loader.Object
                ),
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(string.Format(Resources.Culture, Resources.DuplicateFilter, "upper"))
            );
        }

        [Test]
        public void Load_ShouldPropagateAssemblyLoaderFailures()
        {
            FileNotFoundException expected = new();

            _loader
                .Setup
                (
                    load => load(It.IsAny<string>())
                )
                .Throws(expected);

            FileNotFoundException? error = Assert.Throws<FileNotFoundException>
            (
                () => FilterProviders.Load([$"{c_assemblyName}, {typeof(UpperProvider).FullName}"], _loader.Object)
            );

            Assert.That(error, Is.SameAs(expected));
        }

        [Test]
        public void Load_ShouldHonorCancellationBeforeLoadingTheNextAssembly()
        {
            using CancellationTokenSource cancellation = new();
            string firstPath = Path.GetFullPath(c_assemblyName);
            _loader
                .Setup
                (
                    load => load(firstPath)
                )
                .Callback(cancellation.Cancel)
                .Returns(typeof(UpperProvider).Assembly);

            OperationCanceledException? error = Assert.Throws<OperationCanceledException>
            (
                () => FilterProviders.Load
                (
                    [
                        $"{c_assemblyName}, {typeof(UpperProvider).FullName}",
                        $"other.dll, {typeof(IdentityProvider).FullName}"
                    ],
                    _loader.Object,
                    cancellation.Token
                )
            );

            Assert.That(error!.CancellationToken, Is.EqualTo(cancellation.Token));
            _loader.Verify
            (
                load => load(It.IsAny<string>()),
                Times.Once()
            );
        }
    }

    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "Filter providers must be public for activation.")]
    public sealed class DuplicateUpperProvider : IFilterProvider
    {
        public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters => new UpperProvider().Filters;
    }
}
