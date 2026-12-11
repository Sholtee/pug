/********************************************************************************
* FilterProviderExtensionsTests.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tooling.Common.Tests
{
    using Tooling.Tests;

    [TestFixture]
    internal static class FilterProviderExtensionsTests
    {
        #region Private
        private sealed class ApplicationProvider(IReadOnlyDictionary<string, AsyncFilterDelegate> filters) : IFilterProvider
        {
            public IReadOnlyDictionary<string, AsyncFilterDelegate> Filters { get; } = filters;
        }

        private static RenderOptions RegisterProvider(RenderOptions options, Type providerType, bool useName) => useName
            ? options.WithFilterProvider(providerType.AssemblyQualifiedName!)
            : options.WithFilterProvider(providerType);
        #endregion

        [Test]
        public static void WithFilterProvider_ShouldAcceptApplicationConstructedProviders()
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>("application");
            ApplicationProvider provider = new
            (
                new Dictionary<string, AsyncFilterDelegate>
                {
                    ["custom"] = filter
                }
            );

            RenderOptions updated = RenderOptions.Default.WithFilterProvider(provider);

            Assert.That(updated.Filters["custom"], Is.SameAs(filter));
        }

        [Test]
        public static void WithFilterProvider_ShouldAcceptAValueTypeInstance()
        {
            FilterProviderTypes.ValueProvider provider = new();

            RenderOptions updated = RenderOptions.Default.WithFilterProvider(provider);

            Assert.That(updated, Is.Not.SameAs(RenderOptions.Default));
            Assert.That(updated.Filters, Is.Empty);
        }

        [Test]
        public static void WithFilterProvider_ShouldReadTheRegistryOnce()
        {
            Mock<IFilterProvider> provider = new(MockBehavior.Strict);
            provider
                .SetupGet(value => value.Filters)
                .Returns
                (
                    new Dictionary<string, AsyncFilterDelegate>()
                );

            RenderOptions.Default.WithFilterProvider(provider.Object);

            provider.VerifyGet(value => value.Filters, Times.Once);
        }

        [Test]
        public static void WithFilterProvider_ShouldSnapshotBothRegistries()
        {
            AsyncFilterDelegate
                original = static _ => new ValueTask<string>("original"),
                supplied = static _ => new ValueTask<string>("supplied");

            Dictionary<string, AsyncFilterDelegate>
                existing = new() { ["existing"] = original },
                additions = new() { ["supplied"] = supplied };

            RenderOptions
                options = new() { Filters = existing, PrettyPrint = true },
                updated = options.WithFilterProvider
                (
                    new ApplicationProvider(additions)
                );

            existing.Clear();
            additions.Clear();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated, Is.Not.SameAs(options));
                    Assert.That(updated.PrettyPrint, Is.True);
                    Assert.That(updated.Filters.Keys, Is.EquivalentTo(new[] { "existing", "supplied" }));
                    Assert.That(updated.Filters["existing"], Is.SameAs(original));
                    Assert.That(updated.Filters["supplied"], Is.SameAs(supplied));
                }
            );
        }

        [Test]
        public static void WithFilterProvider_ShouldReplaceNamesUsingTheExistingComparer()
        {
            AsyncFilterDelegate
                original = static _ => new ValueTask<string>("original"),
                supplied = static _ => new ValueTask<string>("supplied");

            RenderOptions
                options = new RenderOptions()
                    .WithFilterNameComparer(StringComparer.OrdinalIgnoreCase)
                    .WithFilter("CUSTOM", original),
                updated = options.WithFilterProvider
                (
                    new ApplicationProvider
                    (
                       new Dictionary<string, AsyncFilterDelegate>
                       {
                           ["custom"] = supplied
                       }
                    )
                );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.Filters, Has.Count.EqualTo(1));
                    Assert.That(updated.Filters["CUSTOM"], Is.SameAs(supplied));
                    Assert.That(options.Filters["CUSTOM"], Is.SameAs(original));
                }
            );
        }

        [Test]
        public static void WithFilterProvider_ShouldKeepCaseDistinctNamesByDefault()
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);

            RenderOptions updated = RenderOptions.Default.WithFilterProvider
            (
                new ApplicationProvider
                (
                    new Dictionary<string, AsyncFilterDelegate>
                    {
                        ["custom"] = filter,
                        ["CUSTOM"] = filter
                    }
                )
            );

            Assert.That(updated.Filters.Keys, Is.EquivalentTo(new[] { "custom", "CUSTOM" }));
        }

        [Test]
        public static void WithFilterProvider_ShouldRejectNullOptionsForAnInstance()
        {
            RenderOptions options = null!;
            IFilterProvider provider = new FilterProviderTypes.UpperProvider();

            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => options.WithFilterProvider(provider)
            );

            Assert.That(error!.ParamName, Is.EqualTo("options"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void WithFilterProvider_ShouldRejectNullOptionsForReflectedProviders(bool useName)
        {
            RenderOptions options = null!;

            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => RegisterProvider(options, typeof(FilterProviderTypes.UpperProvider), useName)
            );

            Assert.That(error!.ParamName, Is.EqualTo("options"));
        }

        [Test]
        public static void WithFilterProvider_ShouldRejectANullInstance()
        {
            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => RenderOptions.Default.WithFilterProvider((IFilterProvider) null!)
            );

            Assert.That(error!.ParamName, Is.EqualTo("provider"));
        }

        [Test]
        public static void WithFilterProvider_ShouldRejectAGenericInstance()
        {
            FilterProviderTypes.GenericProvider<string> provider = new();

            ArgumentException? error = Assert.Throws<ArgumentException>
            (
                () => RenderOptions.Default.WithFilterProvider(provider)
            );

            Assert.That(error!.ParamName, Is.EqualTo("provider"));
        }

        [Test]
        public static void WithFilterProvider_ShouldRejectANullRegistry()
        {
            Mock<IFilterProvider> provider = new(MockBehavior.Strict);
            provider
                .SetupGet(value => value.Filters)
                .Returns((IReadOnlyDictionary<string, AsyncFilterDelegate>) null!);

            ArgumentException? error = Assert.Throws<ArgumentException>
            (
                () => RenderOptions.Default.WithFilterProvider(provider.Object)
            );

            Assert.That(error!.ParamName, Is.EqualTo("provider"));
        }

        [Test]
        public static void WithFilterProvider_ShouldIdentifyInvalidSourceRegistry()
        {
            RenderOptions options = new() { Filters = new Dictionary<string, AsyncFilterDelegate> { ["broken"] = null! } };

            ArgumentException? error = Assert.Throws<ArgumentException>
            (
                () => options.WithFilterProvider
                (
                    new FilterProviderTypes.UpperProvider()
                )
            );

            Assert.That(error!.ParamName, Is.EqualTo("options"));
        }

        [Test]
        public static void WithFilterProvider_ShouldRejectAMissingDelegate()
        {
            ApplicationProvider provider = new
            (
                new Dictionary<string, AsyncFilterDelegate>
                {
                    ["broken"] = null!
                }
            );

            ArgumentException? error = Assert.Throws<ArgumentException>
            (
                () => RenderOptions.Default.WithFilterProvider(provider)
            );

            Assert.That(error!.ParamName, Is.EqualTo("filters"));
        }

        [TestCase(typeof(string), false)]
        [TestCase(typeof(IFilterProvider), false)]
        [TestCase(typeof(FilterProviderTypes.NonPublicProvider), false)]
        [TestCase(typeof(FilterProviderTypes.AbstractProvider), false)]
        [TestCase(typeof(FilterProviderTypes.PrivateConstructorProvider), false)]
        [TestCase(typeof(FilterProviderTypes.ParameterizedProvider), false)]
        [TestCase(typeof(FilterProviderTypes.ValueProvider), false)]
        [TestCase(typeof(FilterProviderTypes.GenericProvider<>), false)]
        [TestCase(typeof(FilterProviderTypes.GenericProvider<string>), false)]
        [TestCase(typeof(FilterProviderTypes.ParameterizedProvider), true)]
        public static void WithFilterProvider_ShouldRejectUnsupportedReflectedTypes(Type providerType, bool useName)
        {
            ArgumentException? error = Assert.Throws<ArgumentException>
            (
                () => RegisterProvider(RenderOptions.Default, providerType, useName)
            );

            Assert.That(error!.ParamName, Is.EqualTo("providerType"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void WithFilterProvider_ShouldPreserveConstructorFailures(bool useName)
        {
            InvalidOperationException? error = Assert.Throws<InvalidOperationException>
            (
                () => RegisterProvider(RenderOptions.Default, typeof(FilterProviderTypes.ThrowingConstructorProvider), useName)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error!.Message, Is.EqualTo("Provider construction failed."));
                    Assert.That(error.StackTrace, Does.Contain(nameof(FilterProviderTypes.ThrowingConstructorProvider)));
                }
            );
        }

        [Test]
        public static async Task WithFilterProvider_ShouldConstructANewProviderForEachRegistration()
        {
            RenderOptions
                first = RenderOptions.Default.WithFilterProvider(typeof(FilterProviderTypes.InstanceProvider)),
                second = RenderOptions.Default.WithFilterProvider(typeof(FilterProviderTypes.InstanceProvider));

            string firstId = await first.Filters["instance"](FilterRequest.Empty).ConfigureAwait(false);
            string secondId = await second.Filters["instance"](FilterRequest.Empty).ConfigureAwait(false);

            Assert.That(secondId, Is.Not.EqualTo(firstId));
        }

        [Test]
        public static void WithFilterProvider_ShouldRejectANullType()
        {
            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => RenderOptions.Default.WithFilterProvider((Type) null!)
            );

            Assert.That(error!.ParamName, Is.EqualTo("providerType"));
        }

        [Test]
        public static void WithFilterProvider_ShouldRejectANullTypeName()
        {
            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => RenderOptions.Default.WithFilterProvider((string) null!)
            );

            Assert.That(error!.ParamName, Is.EqualTo("assemblyQualifiedTypeName"));
        }

        [Test]
        public static void WithFilterProvider_ShouldResolveTypeNamesCaseSensitively()
        {
            string name = $"{typeof(FilterProviderTypes.UpperProvider).FullName!.ToUpperInvariant()}, {typeof(FilterProviderTypes).Assembly.FullName}";

            Assert.Throws<TypeLoadException>
            (
                () => RenderOptions.Default.WithFilterProvider(name)
            );
        }
    }
}
