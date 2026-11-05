/********************************************************************************
* FilterHelpersTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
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

        [TestCase("Denes", "# Welcome 42Denes!")]
        [TestCase(null, "# Welcome 42!")]
        public static async Task WriteAsync_ShouldConcatenateContentSegmentsInOrder(string? objectText, string expected)
        {
            Mock<object> content = new();
            content
                .Setup
                (
                    value => value.ToString()
                )
                .Returns(objectText!);
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback(It.IsAny<FilterRequest>(), It.IsAny<CancellationToken>())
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
                [
                    "# Welcome ",
                    42,
                    null,
                    content.Object,
                    '!'
                ],
                []
            )
            .ConfigureAwait(false);

            filter.Verify
            (
                callback => callback(It.Is<FilterRequest>(request => request.Content == expected), It.IsAny<CancellationToken>()),
                Times.Once
            );
        }

        [Test]
        public static async Task WriteAsync_ShouldPassDuplicateArgumentsInSourceOrder()
        {
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback(It.IsAny<FilterRequest>(), It.IsAny<CancellationToken>())
                )
                .Returns
                (
                    new ValueTask<string>(string.Empty)
                );
            Dictionary<string, AsyncFilterDelegate> filters = new() { ["markdown"] = filter.Object };
            using HtmlWriter htmlWriter = new(Stream.Null);

            KeyValuePair<string, object?>[] args =
            [
                new KeyValuePair<string, object?>("flavor", "commonmark"),
                new KeyValuePair<string, object?>("flavor", "markdown"),
                new KeyValuePair<string, object?>("Flavor", null),
                new KeyValuePair<string, object?>("sanitize", true)
            ];

            await FilterHelpers.WriteAsync
            (
                htmlWriter,
                filters,
                "markdown",
                [],
                args
            )
            .ConfigureAwait(false);

            filter.Verify
            (
                callback => callback
                (
                    It.Is<FilterRequest>(request => request.Arguments.SequenceEqual(args)),
                    It.IsAny<CancellationToken>()
                ),
                Times.Once
            );
        }

        [Test]
        public static async Task WriteAsync_ShouldReuseEmptyRequestWithoutContentOrArguments()
        {
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback(It.IsAny<FilterRequest>(), It.IsAny<CancellationToken>())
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
                callback => callback
                (
                    It.Is<FilterRequest>(request => ReferenceEquals(request, FilterRequest.Empty)),
                    It.IsAny<CancellationToken>()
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
                    filter => filter(It.IsAny<FilterRequest>(), It.IsAny<CancellationToken>())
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

        [Test]
        public static async Task WriteAsync_ShouldForwardWriterCancellationToken()
        {
            using CancellationTokenSource source = new();
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback
                    (
                        It.IsAny<FilterRequest>(),
                        source.Token
                    )
                )
                .Returns
                (
                    new ValueTask<string>(string.Empty)
                );
            using HtmlWriter writer = new(Stream.Null, source.Token);

            await FilterHelpers.WriteAsync
            (
                writer,
                new Dictionary<string, AsyncFilterDelegate>
                {
                    ["plain"] = filter.Object
                },
                "plain"
            )
            .ConfigureAwait(false);

            filter.Verify
            (
                callback => callback
                (
                    It.Is<FilterRequest>(request => request.Content == string.Empty),
                    source.Token
                ),
                Times.Once
            );
        }

        [Test]
        public static void WriteAsync_ShouldRejectResultWhenFilterCancelsInvocation()
        {
            using CancellationTokenSource source = new();
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback
                    (
                        It.IsAny<FilterRequest>(),
                        source.Token
                    )
                )
                .Callback(source.Cancel)
                .Returns
                (
                    new ValueTask<string>("discarded")
                );
            using MemoryStream output = new();
            using HtmlWriter writer = new(output, source.Token);

            OperationCanceledException exception = Assert.ThrowsAsync<OperationCanceledException>
            (
                async () => await FilterHelpers.WriteAsync
                (
                    writer,
                    new Dictionary<string, AsyncFilterDelegate>
                    {
                        ["plain"] = filter.Object
                    },
                    "plain"
                )
                .ConfigureAwait(false)
            )!;
            writer.Abort();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(source.Token));
                    Assert.That(output.Length, Is.Zero);
                }
            );
        }
    }
}
