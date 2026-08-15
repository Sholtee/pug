/********************************************************************************
* TemplateSourceIdentityTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class TemplateSourceIdentityTests
    {
        [Test]
        public static void Equals_ShouldRejectDifferentRuntimeType()
        {
            TemplateSourceIdentity identity = new(filePath: null);

            Assert.That(identity.Equals(new object()), Is.False);
        }
    }
}
