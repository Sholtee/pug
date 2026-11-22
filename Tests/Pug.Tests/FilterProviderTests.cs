/********************************************************************************
* FilterProviderTests.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal static class FilterProviderTests
    {
        [Test]
        public static void Create_ShouldConstructANewSelectedProviderForEachCall()
        {
            IFilterProvider
                first = FilterProvider.Create(typeof(FilterProviderTypes.UpperProvider)),
                second = FilterProvider.Create(typeof(FilterProviderTypes.UpperProvider));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(first, Is.TypeOf<FilterProviderTypes.UpperProvider>());
                    Assert.That(second, Is.TypeOf<FilterProviderTypes.UpperProvider>());
                    Assert.That(second, Is.Not.SameAs(first));
                }
            );
        }

        [Test]
        public static void Create_ShouldRejectANullType()
        {
            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => FilterProvider.Create(null!)
            );

            Assert.That(error!.ParamName, Is.EqualTo("providerType"));
        }

        [TestCase(typeof(string))]
        [TestCase(typeof(IFilterProvider))]
        [TestCase(typeof(FilterProviderTypes.NonPublicProvider))]
        [TestCase(typeof(FilterProviderTypes.AbstractProvider))]
        [TestCase(typeof(FilterProviderTypes.PrivateConstructorProvider))]
        [TestCase(typeof(FilterProviderTypes.ParameterizedProvider))]
        [TestCase(typeof(FilterProviderTypes.ValueProvider))]
        [TestCase(typeof(FilterProviderTypes.GenericProvider<>))]
        [TestCase(typeof(FilterProviderTypes.GenericProvider<string>))]
        public static void Create_ShouldRejectUnsupportedTypes(Type providerType)
        {
            ArgumentException? error = Assert.Throws<ArgumentException>
            (
                () => FilterProvider.Create(providerType)
            );

            Assert.That(error!.ParamName, Is.EqualTo("providerType"));
        }

        [Test]
        public static void Create_ShouldPreserveConstructorFailures()
        {
            InvalidOperationException? error = Assert.Throws<InvalidOperationException>
            (
                () => FilterProvider.Create(typeof(FilterProviderTypes.ThrowingConstructorProvider))
            );

            Assert.That(error!.Message, Is.EqualTo("Provider construction failed."));
            Assert.That(error.StackTrace, Does.Contain(nameof(FilterProviderTypes.ThrowingConstructorProvider) + ".ctor"));
        }
    }
}
