/********************************************************************************
* FilterHelpersTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    [TestFixture]
    internal sealed class FilterHelpersTests
    {
        [Test]
        public static void WriteAsync_ShouldThrowForMissingFilter()
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);

            KeyNotFoundException exception = Assert.ThrowsAsync<KeyNotFoundException>
            (
                async () => await FilterHelpers.WriteAsync(htmlWriter, new Dictionary<string, FilterDelegate>(0), "markdown").ConfigureAwait(false)
            )!;

            Assert.Multiple(() =>
            {
                Assert.That(exception.Message, Is.EqualTo("Filter \"markdown\" is not registered."));
                Assert.That(output.Length, Is.Zero);
            });
        }

        [Test]
        public static async Task WriteAsync_ShouldBuildContentAndArgumentsAndWriteRawResult()
        {
            string? actualContent = null;
            IReadOnlyDictionary<string, object?>? actualArguments = null;
            Dictionary<string, FilterDelegate> filters = new(StringComparer.OrdinalIgnoreCase);
            filters["markdown"] = (content, arguments) =>
            {
                actualContent = content;
                actualArguments = arguments;
                return new ValueTask<string>("<h1>Welcome Denes</h1>");
            };

            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                await FilterHelpers.WriteAsync
                (
                    htmlWriter,
                    filters,
                    "markdown",
                    ["# Welcome ", "Denes"],
                    [new("flavor", "markdown"), new("flavor", "commonmark"), new("sanitize", true)]
                ).ConfigureAwait(false);
            }

            Assert.Multiple(() =>
            {
                Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<h1>Welcome Denes</h1>"));
                Assert.That(actualContent, Is.EqualTo("# Welcome Denes"));
                Assert.That(actualArguments, Has.Count.EqualTo(2));
                Assert.That(actualArguments!["flavor"], Is.EqualTo("commonmark"));
                Assert.That(actualArguments["sanitize"], Is.EqualTo(true));
            });
        }

        [Test]
        public static async Task WriteAsync_ShouldUseEmptyContentAndStableArguments()
        {
            string? actualContent = null;
            IReadOnlyDictionary<string, object?>? firstArguments = null, secondArguments = null;
            int invocation = 0;
            Dictionary<string, FilterDelegate> filters = new(StringComparer.OrdinalIgnoreCase);
            filters["plain"] = (content, arguments) =>
            {
                actualContent = content;
                if (invocation++ is 0)
                    firstArguments = arguments;
                else
                    secondArguments = arguments;

                return new ValueTask<string>("plain");
            };

            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                await FilterHelpers.WriteAsync(htmlWriter, filters, "plain").ConfigureAwait(false);
                await FilterHelpers.WriteAsync(htmlWriter, filters, "plain").ConfigureAwait(false);
            }

            Assert.Multiple(() =>
            {
                Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("plainplain"));
                Assert.That(actualContent, Is.Empty);
                Assert.That(firstArguments, Is.Empty);
                Assert.That(secondArguments, Is.SameAs(firstArguments));
            });
        }
    }
}
