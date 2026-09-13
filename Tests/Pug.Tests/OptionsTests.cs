/********************************************************************************
* OptionsTests.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class OptionsTests
    {
        [Test]
        public static void Initializer_ShouldExposeDataAndEmptyFilterRegistry()
        {
            object data = new();
            Options<object> options = new()
            {
                Data = data
            };

            Assert.Multiple(() =>
            {
                Assert.That(options.Data, Is.SameAs(data));
                Assert.That(options.Filters, Is.Empty);
                Assert.That(options.PrettyPrint, Is.False);
            });
        }

        [Test]
        public static void Data_ShouldThrowForNullValue() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new Options<string>
            {
                Data = null!
            }
        );

        [Test]
        public static void Filters_ShouldBeCaseInsensitiveAndImmutable()
        {
            Options options = new();
            FilterDelegate filter = static (_, _) => new ValueTask<string>(string.Empty);
            Options updatedOptions = options with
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
                actualData = options.Data;
                return default;
            };

            ValueTask render = renderer
            (
                null!,
                new Options<string>
                {
                    Data = c_data
                }
            );

            Assert.That(actualData, Is.EqualTo(c_data));
            return render.AsTask();
        }
    }
}
