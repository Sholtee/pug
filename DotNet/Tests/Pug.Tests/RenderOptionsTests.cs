/********************************************************************************
* RenderOptionsTests.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Moq;
using NUnit.Framework;

namespace Pug.Tests
{
    [TestFixture]
    internal sealed class RenderOptionsTests
    {
        private static void AssertRejectsInvalidSourceRegistry(Action<RenderOptions> copy)
        {
            Dictionary<string, AsyncFilterDelegate> filters = new() { ["broken"] = null! };
            RenderOptions options = new() { Filters = filters };

            ArgumentException? exception = Assert.Throws<ArgumentException>
            (
                () => copy(options)
            );

            Assert.That(exception!.ParamName, Is.EqualTo("options"));
        }

        [Test]
        public static void Default_ShouldReturnSharedInstance()
        {
            Assert.That(RenderOptions.Default, Is.SameAs(RenderOptions.Default));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Filters_ShouldBeEmptyByDefault(bool useSharedDefault)
        {
            RenderOptions options = useSharedDefault ? RenderOptions.Default : new RenderOptions();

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
            RenderOptions options = useSharedDefault ? RenderOptions.Default : new RenderOptions();

            Assert.That(options.PrettyPrint, Is.False);
        }

        [Test]
        public static void WithFilterNameComparer_ShouldCopyExistingFiltersUsingSelectedComparer()
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);
            Dictionary<string, AsyncFilterDelegate> filters = new(StringComparer.OrdinalIgnoreCase) { ["markdown"] = filter };
            RenderOptions
                options = new() { Filters = filters },
                updated = options.WithFilterNameComparer(StringComparer.Ordinal);

            filters.Clear();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.Filters["markdown"], Is.SameAs(filter));
                    Assert.That(updated.Filters.ContainsKey("MARKDOWN"), Is.False);
                }
            );
        }

        // Turkish case folding treats "i" and "İ" (U+0130) as the same name.
        // The initializer inserts "İ" first, but the ordinal SortedDictionary enumerates "i" first.
        // When the names compare equal, the copy keeps the first key ("i") and the last delegate (from "İ").
        [Test]
        [SetCulture("tr-TR")]
        public static void WithFilterNameComparer_ShouldKeepLastEqualNameInEnumerationOrder()
        {
            AsyncFilterDelegate
                first = static _ => new ValueTask<string>("first"),
                last = static _ => new ValueTask<string>("last");
            SortedDictionary<string, AsyncFilterDelegate> filters = new(StringComparer.Ordinal)
            {
                ["İ"] = last,
                ["i"] = first
            };
            RenderOptions
                options = new() { Filters = filters },
                updated = options.WithFilterNameComparer(StringComparer.CurrentCultureIgnoreCase);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.Filters.Keys, Is.EqualTo(new[] { "i" }));
                    Assert.That(updated.Filters["i"], Is.SameAs(last));
                }
            );
        }

        [Test]
        public static void WithFilterNameComparer_ShouldPreserveComparerAcrossRegistrations()
        {
            AsyncFilterDelegate
                lower = static _ => new ValueTask<string>("lower"),
                upper = static _ => new ValueTask<string>("upper");

            RenderOptions options = RenderOptions.Default
                .WithFilterNameComparer(StringComparer.OrdinalIgnoreCase)
                .WithFilter("markdown", lower)
                .WithFilters
                (
                    new KeyValuePair<string, AsyncFilterDelegate>("MARKDOWN", upper)
                );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(options.Filters, Has.Count.EqualTo(1));
                    Assert.That(options.Filters["MarkDown"], Is.SameAs(upper));
                }
            );
        }

        [Test]
        public static void WithFilterNameComparer_ShouldIdentifyInvalidSourceRegistry() => AssertRejectsInvalidSourceRegistry
        (
            static options => options.WithFilterNameComparer(StringComparer.Ordinal)
        );

        [Test]
        public static void WithFilterNameComparer_ShouldRejectNullOptions()
        {
            RenderOptions options = null!;

            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => options.WithFilterNameComparer(StringComparer.OrdinalIgnoreCase)
            );

            Assert.That(error!.ParamName, Is.EqualTo("options"));
        }

        [Test]
        public static void WithFilterNameComparer_ShouldThrowForNullComparer()
        {
            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>
            (
                () => RenderOptions.Default.WithFilterNameComparer(null!)
            );

            Assert.That(exception!.ParamName, Is.EqualTo("comparer"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void WithFilter_ShouldAddFilterWithoutMutatingOriginalOptions(bool useSharedDefault)
        {
            RenderOptions options = useSharedDefault ? RenderOptions.Default : new RenderOptions();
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
        public static void WithFilter_ShouldUseCaseSensitiveNamesByDefault()
        {
            RenderOptions options = new RenderOptions().WithFilter("markdown", static _ => new ValueTask<string>(string.Empty));

            Assert.That(options.Filters.ContainsKey("MARKDOWN"), Is.False);
        }

        [Test]
        public static void WithFilter_ShouldCopyAssignedFilters()
        {
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);
            Dictionary<string, AsyncFilterDelegate> filters = new(StringComparer.OrdinalIgnoreCase) { ["markdown"] = filter };
            RenderOptions options = new() { Filters = filters };

            RenderOptions updated = options.WithFilter("custom", filter);
            filters.Clear();

            Assert.That(updated.Filters["MARKDOWN"], Is.SameAs(filter));
        }

        [Test]
        public static void WithFilter_ShouldUseOrdinalNamesWhenCopyingSortedRegistry()
        {
            AsyncFilterDelegate
                first = static _ => new ValueTask<string>("first"),
                second = static _ => new ValueTask<string>("second");

            RenderOptions
                options = new()
                {
                    Filters = new SortedDictionary<string, AsyncFilterDelegate>(StringComparer.OrdinalIgnoreCase) { ["MARKDOWN"] = first }
                },
                updated = options.WithFilter("markdown", second);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.Filters["MARKDOWN"], Is.SameAs(first));
                    Assert.That(updated.Filters["markdown"], Is.SameAs(second));
                }
            );
        }

        [Test]
        public static void WithFilter_ShouldRejectNullOptions()
        {
            RenderOptions options = null!;
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);

            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => options.WithFilter("filter", filter)
            );

            Assert.That(error!.ParamName, Is.EqualTo("options"));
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
        public static void WithFilter_ShouldIdentifyInvalidSourceRegistry() => AssertRejectsInvalidSourceRegistry
        (
            static options => options.WithFilter("valid", static _ => default)
        );

        [Test]
        public static void WithFilter_ShouldThrowForNullDelegate()
        {
            ArgumentNullException? exception = Assert.Throws<ArgumentNullException>
            (
                static () => new RenderOptions().WithFilter("markdown", null!)
            );

            Assert.That(exception!.ParamName, Is.EqualTo("filterDelegate"));
        }

        [Test]
        public static void WithFilter_ShouldOverrideExistingFilter()
        {
            AsyncFilterDelegate
                first = static _ => new ValueTask<string>("first"),
                second = static _ => new ValueTask<string>("second");

            RenderOptions options = new RenderOptions()
                .WithFilter("markdown", first);

            RenderOptions updated = options.WithFilter("markdown", second);

            Assert.That(updated.Filters, Has.Count.EqualTo(1));
            Assert.That(updated.Filters["markdown"], Is.SameAs(second));
        }

        [Test]
        public static void WithFilters_ShouldRetainCustomDictionaryComparerAcrossCopies()
        {
            Mock<IEqualityComparer<string>> comparer = new(MockBehavior.Strict);
            comparer
                .Setup
                (
                    value => value.GetHashCode
                    (
                        It.IsAny<string>()
                    )
                )
                .Returns(0);
            comparer
                .Setup
                (
                    value => value.Equals
                    (
                        It.IsAny<string>(),
                        It.IsAny<string>()
                    )
                )
                .Returns((string left, string right) => left.Length == right.Length);

            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);

            Dictionary<string, AsyncFilterDelegate> filters = new(comparer.Object) { ["one"] = filter };

            RenderOptions
                options = new() { Filters = filters },
                updated = options.WithFilters();

            Assert.That(updated.Filters["two"], Is.SameAs(filter));
        }

        [Test]
        [SetCulture("tr-TR")]
        public static void WithFilters_ShouldUseOrdinalNamesByDefault()
        {
            RenderOptions options = new RenderOptions()
                .WithFilters
                (
                    new KeyValuePair<string, AsyncFilterDelegate>("é", static _ => new ValueTask<string>(string.Empty))
                );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(options.Filters.ContainsKey("É"), Is.False);
                    Assert.That(options.Filters.ContainsKey("e\u0301"), Is.False);
                }
            );
        }

        [Test]
        public static void WithFilters_ShouldPreserveOtherOptionsInCopy()
        {
            RenderOptions
                options = RenderOptions.Default with { PrettyPrint = true },
                updated = options.WithFilters
                (
                    new KeyValuePair<string, AsyncFilterDelegate>("markdown", static _ => new ValueTask<string>(string.Empty))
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
            RenderOptions
                options = new(),
                updated = options.WithFilters();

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
        public static void WithFilters_ShouldIdentifyInvalidSourceRegistry() => AssertRejectsInvalidSourceRegistry
        (
            static options => options.WithFilters()
        );

        [Test]
        public static void WithFilters_ShouldRejectNullOptions()
        {
            RenderOptions options = null!;
            AsyncFilterDelegate filter = static _ => new ValueTask<string>(string.Empty);
            KeyValuePair<string, AsyncFilterDelegate> entry = new("filter", filter);

            ArgumentNullException? error = Assert.Throws<ArgumentNullException>
            (
                () => options.WithFilters(entry)
            );

            Assert.That(error!.ParamName, Is.EqualTo("options"));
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
