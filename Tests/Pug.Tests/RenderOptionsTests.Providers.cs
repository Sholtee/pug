/********************************************************************************
* RenderOptionsTests.Providers.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tests
{
    internal sealed partial class RenderOptionsTests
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
        public static void WithFilterProvider_ShouldIdentifyInvalidSourceRegistry() => AssertRejectsInvalidSourceRegistry
        (
            static options => options.WithFilterProvider
            (
                new FilterProviderTypes.UpperProvider()
            )
        );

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

        [TestCase(false)]
        [TestCase(true)]
        public static async Task WithFilterProvider_ShouldRegisterReflectedProvidersUsingExistingOptions(bool useName)
        {
            AsyncFilterDelegate original = static _ => new ValueTask<string>("original");

            RenderOptions
                options = new RenderOptions { PrettyPrint = true }
                    .WithFilterNameComparer(StringComparer.OrdinalIgnoreCase)
                    .WithFilter("UPPER", original)
                    .WithFilter("existing", original),
                updated = RegisterProvider(options, typeof(FilterProviderTypes.UpperProvider), useName);

            string rendered = await updated.Filters["upper"]
            (
                new FilterRequest
                {
                    Content = "content",
                    Arguments = []
                }
            ).ConfigureAwait(false);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(rendered, Is.EqualTo("CONTENT"));
                    Assert.That(updated.PrettyPrint, Is.True);
                    Assert.That(updated, Is.Not.SameAs(options));
                    Assert.That(updated.Filters, Is.Not.SameAs(options.Filters));
                    Assert.That(updated.Filters["UPPER"], Is.SameAs(updated.Filters["upper"]));
                    Assert.That(updated.Filters["existing"], Is.SameAs(original));
                    Assert.That(options.Filters["UPPER"], Is.SameAs(original));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void WithFilterProvider_ShouldRejectUnsupportedReflectedTypes(bool useName)
        {
            ArgumentException? error = Assert.Throws<ArgumentException>
            (
                () => RegisterProvider(RenderOptions.Default, typeof(FilterProviderTypes.ParameterizedProvider), useName)
            );

            Assert.That(error!.ParamName, Is.EqualTo("providerType"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void WithFilterProvider_ShouldPreserveConstructorFailures(bool useName)
        {
            TargetInvocationException? error = Assert.Throws<TargetInvocationException>
            (
                () => RegisterProvider(RenderOptions.Default, typeof(FilterProviderTypes.ThrowingConstructorProvider), useName)
            );

            Assert.That(error!.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(error.InnerException!.Message, Is.EqualTo("Provider construction failed."));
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
