/********************************************************************************
* ReferenceAssembliesTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Internals;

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
    }
}
