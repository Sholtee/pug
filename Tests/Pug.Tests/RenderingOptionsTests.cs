/********************************************************************************
* RenderingOptionsTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class RenderingOptionsTests
    {
        [Test]
        public static void Initializer_ShouldExposeModelAndEmptyFilterRegistry()
        {
            object data = new();
            RenderingOptions<object> options = new()
            {
                Model = data
            };

            Assert.Multiple(() =>
            {
                Assert.That(options.Model, Is.SameAs(data));
                Assert.That(options.Filters, Is.Empty);
                Assert.That(options.PrettyPrint, Is.False);
            });
        }

        [Test]
        public static void Model_ShouldThrowForNullValue() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new RenderingOptions<string>
            {
                Model = null!
            }
        );

        [Test]
        public static void Filters_ShouldBeCaseInsensitiveAndImmutable()
        {
            RenderingOptions options = new();
            FilterDelegate filter = static (_, _) => new ValueTask<string>(string.Empty);
            RenderingOptions updatedOptions = options with
            {
                Filters = options.Filters.Add("markdown", filter)
            };

            Assert.Multiple(() =>
            {
                Assert.That(options.Filters, Is.Empty);
                Assert.That(updatedOptions.Filters["markdown"], Is.SameAs(filter));
                Assert.That(updatedOptions.Filters["MARKDOWN"], Is.SameAs(filter));
            });
        }

        [Test]
        public static Task RenderDelegate_ShouldReceiveTypedOptions()
        {
            const string c_data = "page data";
            string? actualData = null;
            RenderDelegate<string> renderer = (stm, options) =>
            {
                actualData = options.Model;
                return default;
            };

            ValueTask render = renderer
            (
                null!,
                new RenderingOptions<string>
                {
                    Model = c_data
                }
            );

            Assert.That(actualData, Is.EqualTo(c_data));
            return render.AsTask();
        }
    }
}
