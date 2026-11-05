/********************************************************************************
* FilterRequestTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class FilterRequestTests
    {
        [Test]
        public static void Initializer_ShouldPreserveContentAndOrderedArguments()
        {
            KeyValuePair<string, object?>[] expected = [new("value", null), new("Value", 42)];
            FilterRequest request = new()
            {
                Content = "text",
                Arguments = [new("value", null), new("Value", 42)]
            };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(request.Content, Is.EqualTo("text"));
                    Assert.That(request.Arguments, Is.EqualTo(expected));
                }
            );
        }

        [Test]
        public static void Empty_ShouldReturnSharedEmptyRequest()
        {
            FilterRequest request = FilterRequest.Empty;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(FilterRequest.Empty, Is.SameAs(request));
                    Assert.That(request.Content, Is.Empty);
                    Assert.That(request.Arguments, Is.Empty);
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
