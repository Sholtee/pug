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
        public static void WithFilter_ShouldAddCaseInsensitiveFilterWithoutMutatingOptions()
        {
            RenderingOptions options = new();
            AsyncFilterDelegate filter = static (_, _) => new ValueTask<string>(string.Empty);
            RenderingOptions updatedOptions = options.WithFilter("markdown", filter);

            Assert.Multiple(() =>
            {
                Assert.That(options.Filters, Is.Empty);
                Assert.That(updatedOptions.Filters["markdown"], Is.SameAs(filter));
                Assert.That(updatedOptions.Filters["MARKDOWN"], Is.SameAs(filter));
            });
        }

        [Test]
        public static void WithFilter_ShouldThrowForNullName()
        {
            AsyncFilterDelegate filter = static (_, _) => new ValueTask<string>(string.Empty);

            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>
            (
                () => new RenderingOptions().WithFilter(null!, filter)
            );

            Assert.That(exception!.ParamName, Is.EqualTo("filterName"));
        }

        [Test]
        public static void WithFilter_ShouldThrowForNullDelegate()
        {
            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>
            (
                static () => new RenderingOptions().WithFilter("markdown", null!)
            );

            Assert.That(exception!.ParamName, Is.EqualTo("filterDelegate"));
        }

        [Test]
        public static void WithFilter_ShouldThrowForExistingNameWithDifferentDelegate()
        {
            AsyncFilterDelegate first = static (_, _) => new ValueTask<string>("first");
            AsyncFilterDelegate second = static (_, _) => new ValueTask<string>("second");
            RenderingOptions options = new RenderingOptions().WithFilter("markdown", first);

            Assert.Throws<ArgumentException>(() => options.WithFilter("MARKDOWN", second));
        }

        [Test]
        public static Task AsyncRenderDelegate_ShouldReceiveTypedOptions()
        {
            const string c_data = "page data";
            string? actualData = null;
            AsyncRenderDelegate<string> renderer = (stm, options) =>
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
