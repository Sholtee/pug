/********************************************************************************
* FilterRequestTests.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Threading;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class FilterRequestTests
    {
        [Test]
        public static void Initializer_ShouldDefaultToNoCancellation()
        {
            FilterRequest request = new() { Content = string.Empty, Arguments = [] };

            Assert.That(request.CancellationToken, Is.EqualTo(CancellationToken.None));
        }

        [Test]
        public static void Empty_ShouldExposeDefaultFilterInputs()
        {
            FilterRequest request = FilterRequest.Empty;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(request.Content, Is.Empty);
                    Assert.That(request.Arguments, Is.Empty);
                    Assert.That(request.CancellationToken, Is.EqualTo(CancellationToken.None));
                }
            );
        }

        [Test]
        public static void Default_ShouldExposeEmptyFilterInputs()
        {
            FilterRequest request = default;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(request.Content, Is.Empty);
                    Assert.That(request.Arguments, Is.Empty);
                    Assert.That(request.CancellationToken, Is.EqualTo(CancellationToken.None));
                }
            );
        }

        [Test]
        public static void Content_ShouldRejectNull()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>
            (
                static () => new FilterRequest
                {
                    Content = null!,
                    Arguments = []
                }
            )!;

            Assert.That(exception.ParamName, Is.EqualTo("value"));
        }

        [Test]
        public static void Arguments_ShouldRejectNull()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>
            (
                static () => new FilterRequest
                {
                    Content = string.Empty,
                    Arguments = null!
                }
            )!;

            Assert.That(exception.ParamName, Is.EqualTo("value"));
        }
    }
}
