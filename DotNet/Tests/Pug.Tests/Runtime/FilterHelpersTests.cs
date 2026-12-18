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
    using TestUtilities;

    [TestFixture]
    internal sealed class FilterHelpersTests
    {
        private static Func<HtmlWriter, ValueTask> CreateRender(Action<HtmlWriter> write)
        {
            Mock<Func<HtmlWriter, ValueTask>> render = new(MockBehavior.Strict);
            render
                .Setup
                (
                    callback => callback(It.IsAny<HtmlWriter>())
                )
                .Callback(write)
                .Returns(default(ValueTask));
            return render.Object;
        }

        [TestCase(false, "<p><b>café &amp; tea</b></p>")]
        [TestCase(true, "<p>\n  <b>café &amp; tea</b>\n</p>")]
        public static async Task RenderAsync_ShouldReturnFormattedTagHtml(bool prettyPrint, string expected)
        {
            RenderOptions options = new() { PrettyPrint = prettyPrint };
            Func<HtmlWriter, ValueTask> render = CreateRender
            (
                static writer =>
                {
                    writer.WriteStartElement("p");
                    writer.WriteElementString("b", "café & tea");
                    writer.WriteFullEndElement();
                }
            );

            string html = await FilterHelpers.RenderAsync(render, options, CancellationToken.None).ConfigureAwait(false);

            Assert.That(html.NormalizeLineEndings(), Is.EqualTo(expected));
        }

        [Test]
        public static async Task RenderAsync_ShouldAwaitTheCallback()
        {
            using CancellationTokenSource source = new();
            TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Mock<Func<HtmlWriter, ValueTask>> render = new(MockBehavior.Strict);
            render
                .Setup
                (
                    callback => callback
                    (
                        It.Is<HtmlWriter>(writer => writer.CancellationToken == source.Token)
                    )
                )
                .Returns
                (
                    new ValueTask(completion.Task)
                )
                .Verifiable(Times.Once);

            Task<string> rendering = FilterHelpers
                .RenderAsync(render.Object, RenderOptions.Default, source.Token)
                .AsTask();

            Assert.That(rendering.IsCompleted, Is.False);
            completion.SetResult(true);
            await rendering.ConfigureAwait(false);
            render.Verify();
        }

        [Test]
        public static async Task RenderAsync_ShouldObserveCancellationForEmptyOutput()
        {
            CancellationToken token = new(canceled: true);

            OperationCanceledException? exception = await Assert.ThrowsTaskAsync<OperationCanceledException>
            (
                () => FilterHelpers
                    .RenderAsync(static _ => default, RenderOptions.Default, token)
                    .AsTask()
            ).ConfigureAwait(false);

            Assert.That(exception!.CancellationToken, Is.EqualTo(token));
        }

        [Test]
        public static async Task RenderAsync_ShouldPreserveRenderFailureWhenCanceled()
        {
            using CancellationTokenSource source = new();
            InvalidOperationException expected = new();
            Mock<Func<HtmlWriter, ValueTask>> render = new(MockBehavior.Strict);
            render
                .Setup
                (
                    callback => callback
                    (
                        It.Is<HtmlWriter>(tag => tag.CancellationToken == source.Token)
                    )
                )
                .Callback(source.Cancel)
                .Throws(expected);

            InvalidOperationException? actual = await Assert.ThrowsTaskAsync<InvalidOperationException>
            (
                () => FilterHelpers
                    .RenderAsync(render.Object, RenderOptions.Default, source.Token)
                    .AsTask()
            ).ConfigureAwait(false);

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public static async Task WriteAsync_ShouldThrowForMissingFilter()
        {
            using HtmlWriter htmlWriter = new(Stream.Null);

            KeyNotFoundException exception = (await Assert.ThrowsTaskAsync<KeyNotFoundException>
            (
                async () => await FilterHelpers.WriteAsync(htmlWriter, new Dictionary<string, AsyncFilterDelegate>(0), "markdown").ConfigureAwait(false)
            ).ConfigureAwait(false))!;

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
                    callback => callback(It.IsAny<FilterRequest>())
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
                callback => callback(It.Is<FilterRequest>(request => request.Content == expected)),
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
                    callback => callback(It.IsAny<FilterRequest>())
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
                    It.Is<FilterRequest>(request => request.Arguments.SequenceEqual(args))
                ),
                Times.Once
            );
        }

        [Test]
        public static async Task WriteAsync_ShouldPassEmptyContentAndArgumentsForBareFilter()
        {
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback(It.IsAny<FilterRequest>())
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
                    It.Is<FilterRequest>(request => request.Content == string.Empty && request.Arguments.Count == 0)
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
                    filter => filter(It.IsAny<FilterRequest>())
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
        public static async Task WriteAsync_ShouldForwardWriterCancellationToken([Values] bool empty)
        {
            using CancellationTokenSource source = new();
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback
                    (
                        It.Is<FilterRequest>(request => request.CancellationToken == source.Token)
                    )
                )
                .Returns
                (
                    new ValueTask<string>(string.Empty)
                );
            using HtmlWriter writer = new(Stream.Null, source.Token);

            Dictionary<string, AsyncFilterDelegate> filters = new() { ["plain"] = filter.Object };

            if (empty)
                await FilterHelpers.WriteAsync(writer, filters, "plain").ConfigureAwait(false);
            else
                await FilterHelpers.WriteAsync(writer, filters, "plain", ["content"], []).ConfigureAwait(false);

            filter.Verify
            (
                callback => callback
                (
                    It.Is<FilterRequest>(request => request.CancellationToken == source.Token)
                ),
                Times.Once
            );
        }

        [Test]
        public static async Task WriteAsync_ShouldRejectResultWhenFilterCancelsInvocation()
        {
            using CancellationTokenSource source = new();
            Mock<AsyncFilterDelegate> filter = new();
            filter
                .Setup
                (
                    callback => callback
                    (
                        It.Is<FilterRequest>(request => request.CancellationToken == source.Token)
                    )
                )
                .Callback(source.Cancel)
                .Returns
                (
                    new ValueTask<string>("discarded")
                );
            using MemoryStream output = new();
            using HtmlWriter writer = new(output, source.Token);

            OperationCanceledException exception = (await Assert.ThrowsTaskAsync<OperationCanceledException>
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
            ).ConfigureAwait(false))!;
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
