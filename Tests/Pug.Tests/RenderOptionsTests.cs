/********************************************************************************
* RenderOptionsTests.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class RenderOptionsTests
    {
        [Test]
        public static void Default_ShouldReturnSharedInstance()
        {
            Assert.That(RenderOptions.Default, Is.SameAs(RenderOptions.Default));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Filters_ShouldBeEmptyByDefault(bool useSharedDefault)
        {
            RenderOptions options = useSharedDefault ? RenderOptions.Default : new();

            Assert.That(options.Filters, Is.Empty);
        }

        [Test]
        public static void Filters_ShouldThrowForNullRegistry() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new RenderOptions
            {
                Filters = null!
            }
        );

        [TestCase(false)]
        [TestCase(true)]
        public static void PrettyPrint_ShouldBeDisabledByDefault(bool useSharedDefault)
        {
            RenderOptions options = useSharedDefault ? RenderOptions.Default : new();

            Assert.That(options.PrettyPrint, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void WithFilter_ShouldAddFilterWithoutMutatingOriginalOptions(bool useSharedDefault)
        {
            RenderOptions options = useSharedDefault ? RenderOptions.Default : new();
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);

            RenderOptions updatedOptions = options.WithFilter("markdown", filter);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updatedOptions, Is.Not.SameAs(options));
                    Assert.That(options.Filters, Is.Empty);
                    Assert.That(updatedOptions.Filters["markdown"], Is.SameAs(filter));
                }
            );
        }

        [Test]
        public static void WithFilter_ShouldRegisterCaseInsensitiveName()
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);

            RenderOptions options = new RenderOptions().WithFilter("markdown", filter);

            Assert.That(options.Filters["MARKDOWN"], Is.SameAs(filter));
        }

        [Test]
        public static void WithFilter_ShouldCopyAssignedFilters()
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);
            Dictionary<string, AsyncFilterDelegate> filters = new(StringComparer.Ordinal) { ["markdown"] = filter };
            RenderOptions options = new() { Filters = filters };

            RenderOptions updated = options.WithFilter("custom", filter);
            filters.Clear();

            Assert.That(updated.Filters["MARKDOWN"], Is.SameAs(filter));
        }

        [Test]
        public static void WithFilter_ShouldKeepLastCaseInsensitiveDuplicateFromExistingFilters()
        {
            AsyncFilterDelegate
                first = static _ => new ValueTask<string>("first"),
                second = static _ => new ValueTask<string>("second");

            SortedDictionary<string, AsyncFilterDelegate> filters = new(StringComparer.Ordinal)
            {
                ["MARKDOWN"] = first,
                ["markdown"] = second
            };
            RenderOptions options = new() { Filters = filters };

            RenderOptions updated = options.WithFilter("custom", first);

            Assert.That(updated.Filters, Has.Count.EqualTo(2));
            Assert.That(updated.Filters["MarkDown"], Is.SameAs(second));
        }

        [Test]
        public static void WithFilter_ShouldThrowForNullName()
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);

            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>
            (
                () => new RenderOptions().WithFilter(null!, filter)
            );

            Assert.That(exception!.ParamName, Is.EqualTo("filterName"));
        }

        [Test]
        public static void WithFilter_ShouldThrowForNullDelegate()
        {
            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>
            (
                static () => new RenderOptions().WithFilter("markdown", null!)
            );

            Assert.That(exception!.ParamName, Is.EqualTo("filterDelegate"));
        }

        [TestCase("markdown")]
        [TestCase("MARKDOWN")]
        public static void WithFilter_ShouldOverrideExistingFilter(string repeatedName)
        {
            AsyncFilterDelegate
                first = static _ => new ValueTask<string>("first"),
                second = static _ => new ValueTask<string>("second");

            RenderOptions options = new RenderOptions()
                .WithFilter("markdown", first);

            RenderOptions updated = options.WithFilter(repeatedName, second);

            Assert.That(updated.Filters, Has.Count.EqualTo(1));
            Assert.That(updated.Filters["markdown"], Is.SameAs(second));
        }

        [Test]
        [SetCulture("tr-TR")]
        public static void WithFilters_ShouldUseOrdinalCaseInsensitiveNames()
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);

            RenderOptions options = new RenderOptions()
                .WithFilters
                (
                    new KeyValuePair<string, AsyncFilterDelegate>("i", filter)
                );

            Assert.That(options.Filters["I"], Is.SameAs(filter));
        }

        [Test]
        public static void WithFilters_ShouldPreserveOtherOptionsInCopy()
        {
            RenderOptions options = new() { PrettyPrint = true };
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);

            RenderOptions updated = options.WithFilters
            (
                new KeyValuePair<string, AsyncFilterDelegate>("markdown", filter)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated, Is.Not.SameAs(options));
                    Assert.That(updated.PrettyPrint, Is.True);
                }
            );
        }

        [Test]
        public static void WithFilters_ShouldCopyEmptyRegistry()
        {
            RenderOptions options = new();

            RenderOptions updated = options.WithFilters();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated, Is.Not.SameAs(options));
                    Assert.That(updated.Filters, Is.Not.SameAs(options.Filters));
                    Assert.That(updated.Filters, Is.Empty);
                }
            );
        }

        [Test]
        public static void WithFilters_ShouldThrowForNullSequence()
        {
            IReadOnlyCollection<KeyValuePair<string, AsyncFilterDelegate>> filters = null!;

            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>
            (
                () => new RenderOptions().WithFilters(filters)
            );

            Assert.That(exception!.ParamName, Is.EqualTo("filters"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public static void WithFilters_ShouldThrowForNullEntryComponent(bool nullName)
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);
            KeyValuePair<string, AsyncFilterDelegate> entry = new(nullName ? null! : "markdown", nullName ? filter : null!);

            ArgumentException? exception = Assert.Throws<ArgumentException>
            (
                () => new RenderOptions().WithFilters(entry)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception!.ParamName, Is.EqualTo("filters"));
                    Assert.That(exception.Message, Does.StartWith("Filter names and implementations must not be null."));
                }
            );
        }
    }
}
