/********************************************************************************
* MixinBlockTests.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    [TestFixture]
    internal sealed class MixinBlockTests
    {
        [Test]
        public static void Default_ShouldRepresentMissingContent() => Assert.That((bool) default(MixinBlock), Is.False);

        [Test]
        public static void GetAwaiter_ShouldCompleteImmediatelyForMissingContent()
        {
            MixinBlock block = default;

            Assert.That(block.GetAwaiter().IsCompleted, Is.True);
            Assert.DoesNotThrow(() => block.GetAwaiter().GetResult());
        }

        [Test]
        public static void Callback_ShouldRepresentSuppliedContent() => Assert.That((bool) new MixinBlock(static () => default), Is.True);

        [Test]
        public static async Task Await_ShouldInvokeCallback()
        {
            Mock<Func<ValueTask>> callback = new();
            callback.Setup(static callback => callback()).Returns(default(ValueTask));

            MixinBlock block = new(callback.Object);

            await block;

            callback.Verify(static callback => callback(), Times.Once);
        }
    }
}
