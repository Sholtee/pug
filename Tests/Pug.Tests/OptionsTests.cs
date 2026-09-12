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
        public static void Constructor_ShouldExposeDataAndEmptyFilterRegistry()
        {
            object data = new();
            Options<object> options = new(data);

            Assert.Multiple(() =>
            {
                Assert.That(options.Data, Is.SameAs(data));
                Assert.That(options.Filters, Is.Empty);
                Assert.That(options.PrettyPrint, Is.False);
            });
        }

        [Test]
        public static void Constructor_ShouldThrowForNullData() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new Options<string>(null!)
        );

        [Test]
        public static void Filters_ShouldBeCaseInsensitiveAndMutable()
        {
            Options<object> options = new(new object());
            FilterDelegate filter = static (_, _) => new ValueTask<string>(string.Empty);

            options.Filters["markdown"] = filter;

            Assert.Multiple(() =>
            {
                Assert.That(options.Filters["markdown"], Is.SameAs(filter));
                Assert.That(options.Filters["MARKDOWN"], Is.SameAs(filter));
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

            ValueTask render = renderer(null!, new Options<string>(c_data));

            Assert.That(actualData, Is.EqualTo(c_data));
            return render.AsTask();
        }
    }
}
