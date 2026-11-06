/********************************************************************************
* EmptyModelTests.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class EmptyModelTests
    {
        [Test]
        public static void Instance_ShouldReturnSharedModel() => Assert.That(EmptyModel.Instance, Is.SameAs(EmptyModel.Instance));

        [Test]
        public static void Constructor_ShouldPreventPublicInstantiation() => Assert.That(typeof(EmptyModel).GetConstructors(), Is.Empty);
    }
}
