/********************************************************************************
* MixinHelpersTests.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class MixinHelpersTests
    {
        [Test]
        public static Task NoContent_ShouldBeStableNoOpCallback()
        {
            Func<ValueTask> noContent = MixinHelpers.NoContent;

            Assert.That(MixinHelpers.NoContent, Is.SameAs(noContent));
            return noContent().AsTask();
        }
    }
}
