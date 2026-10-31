/********************************************************************************
* FilterHelpersTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    [TestFixture]
    internal sealed class FilterHelpersTests
    {
        [Test]
        public static void WriteAsync_ShouldThrowForMissingFilter()
        {
            using HtmlWriter htmlWriter = new(Stream.Null);

            KeyNotFoundException exception = Assert.ThrowsAsync<KeyNotFoundException>
            (
                async () => await FilterHelpers.WriteAsync(htmlWriter, new Dictionary<string, AsyncFilterDelegate>(0), "markdown").ConfigureAwait(false)
            )!;

            Assert.That(exception.Message, Is.EqualTo("Filter \"markdown\" is not registered."));
        }

        [Test]
        public static async Task WriteAsync_ShouldPassContentSegmentsInOrder()
        {
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    filter => filter(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, object?>>())
                )
                .Returns
                (
                    new ValueTask<string>(string.Empty)
                );
            Dictionary<string, AsyncFilterDelegate> filters = new() { ["markdown"] = filter.Object };
            using HtmlWriter htmlWriter = new(Stream.Null);

            await FilterHelpers.WriteAsync
            (
                htmlWriter,
                filters,
                "markdown",
                ["# Welcome ", "Denes"],
                []
            ).ConfigureAwait(false);

            filter.Verify
            (
                filter => filter("# Welcome Denes", It.IsAny<IReadOnlyDictionary<string, object?>>()),
                Times.Once
            );
        }

        [Test]
        public static async Task WriteAsync_ShouldResolveLaterNamedArguments()
        {
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    filter => filter(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, object?>>())
                )
                .Returns
                (
                    new ValueTask<string>(string.Empty)
                );
            Dictionary<string, AsyncFilterDelegate> filters = new() { ["markdown"] = filter.Object };
            using HtmlWriter htmlWriter = new(Stream.Null);

            await FilterHelpers.WriteAsync
            (
                htmlWriter,
                filters,
                "markdown",
                [],
                [new("flavor", "markdown"), new("flavor", "commonmark"), new("sanitize", true)]
            ).ConfigureAwait(false);

            filter.Verify
            (
                filter => filter
                (
                    It.IsAny<string>(),
                    It.Is<IReadOnlyDictionary<string, object?>>
                    (
                        arguments => arguments.Count == 2 &&
                            Equals(arguments["flavor"], "commonmark") &&
                            Equals(arguments["sanitize"], true)
                    )
                ),
                Times.Once
            );
        }

        [Test]
        public static async Task WriteAsync_ShouldInvokeFilterWithoutContentOrArguments()
        {
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    filter => filter(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, object?>>())
                )
                .Returns
                (
                    new ValueTask<string>(string.Empty)
                );
            Dictionary<string, AsyncFilterDelegate> filters = new() { ["plain"] = filter.Object };
            using HtmlWriter htmlWriter = new(Stream.Null);

            await FilterHelpers.WriteAsync(htmlWriter, filters, "plain").ConfigureAwait(false);

            filter.Verify
            (
                filter => filter
                (
                    string.Empty,
                    It.Is<IReadOnlyDictionary<string, object?>>(arguments => arguments.Count == 0)
                ),
                Times.Once
            );
        }

        [Test]
        public static async Task WriteAsync_ShouldWriteFilterResultWithoutEscaping()
        {
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    filter => filter(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, object?>>())
                )
                .Returns
                (
                    new ValueTask<string>("<h1>Welcome</h1>")
                );
            Dictionary<string, AsyncFilterDelegate> filters = new() { ["markdown"] = filter.Object };
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
                await FilterHelpers.WriteAsync(htmlWriter, filters, "markdown").ConfigureAwait(false);

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<h1>Welcome</h1>"));
        }
    }
}
