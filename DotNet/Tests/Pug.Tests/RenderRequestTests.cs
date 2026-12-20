/********************************************************************************
* RenderRequestTests.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class RenderRequestTests
    {
        [Test]
        public static void Output_ShouldRejectNullAssignment() => Assert.Throws<ArgumentNullException>
        (
            static () => new RenderRequest<EmptyModel>
            {
                Model = EmptyModel.Instance,
                Output = null!
            }
        );

        [Test]
        public static void Model_ShouldRejectNullAssignment() => Assert.Throws<ArgumentNullException>
        (
            static () => new RenderRequest<string>
            {
                Output = Stream.Null,
                Model = null!
            }
        );

        [Test]
        public static void Model_ShouldAllowZero()
        {
            RenderRequest<int> request = new() { Output = Stream.Null, Model = 0 };

            Assert.That(request.Model, Is.Zero);
        }
    }
}
