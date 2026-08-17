/********************************************************************************
* FilterHelpersTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class FilterHelpersTests
    {
        [Test]
        public static async Task ApplyAsync_ShouldInvokeRegisteredFilter()
        {
            string? actualContent = null;
            IReadOnlyDictionary<string, object?>? actualArguments = null;
            IReadOnlyDictionary<string, object?> arguments = new Dictionary<string, object?>
            {
                ["flavor"] = "commonmark",
                ["sanitize"] = true
            };
            Dictionary<string, FilterDelegate> filters = new(StringComparer.OrdinalIgnoreCase);
            filters["markdown"] = (content, suppliedArguments) =>
            {
                actualContent = content;
                actualArguments = suppliedArguments;
                return new ValueTask<string>("<h1>Heading</h1>");
            };

            string result = await FilterHelpers.ApplyAsync(filters, "markdown", "# Heading", arguments).ConfigureAwait(false);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.EqualTo("<h1>Heading</h1>"));
                Assert.That(actualContent, Is.EqualTo("# Heading"));
                Assert.That(actualArguments, Is.SameAs(arguments));
            });
        }

        [Test]
        public static async Task ApplyAsync_ShouldUseOptionsRegistry()
        {
            Dictionary<string, FilterDelegate> filters = new(StringComparer.OrdinalIgnoreCase);
            filters["markdown"] = static (_, _) => new ValueTask<string>("<p>filtered</p>");

            string result = await FilterHelpers.ApplyAsync(filters, "markdown", string.Empty, FilterHelpers.NoArguments).ConfigureAwait(false);

            Assert.That(result, Is.EqualTo("<p>filtered</p>"));
        }

        [Test]
        public static void ApplyAsync_ShouldThrowForMissingFilter()
        {
            KeyNotFoundException exception = Assert.ThrowsAsync<KeyNotFoundException>
            (
                async () => await FilterHelpers.ApplyAsync(new Dictionary<string, FilterDelegate>(0), "markdown", string.Empty, FilterHelpers.NoArguments).ConfigureAwait(false)
            )!;

            Assert.That(exception.Message, Is.EqualTo("Filter \"markdown\" is not registered."));
        }

        [Test]
        public static void NoArguments_ShouldBeStableAndEmpty()
        {
            IReadOnlyDictionary<string, object?> noArguments = FilterHelpers.NoArguments;

            Assert.Multiple(() =>
            {
                Assert.That(FilterHelpers.NoArguments, Is.SameAs(noArguments));
                Assert.That(noArguments, Is.Empty);
            });
        }
    }
}
