/********************************************************************************
* RenderingOptionsTests.cs                                                      *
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
    internal sealed class RenderingOptionsTests
    {
        [Test]
        public static void Model_ShouldPreserveAssignedInstance()
        {
            object data = new();
            RenderingOptions<object> options = new() { Model = data };

            Assert.That(options.Model, Is.SameAs(data));
        }

        [Test]
        public static void Filters_ShouldBeEmptyByDefault()
        {
            Assert.That(new RenderingOptions().Filters, Is.Empty);
        }

        [Test]
        public static void Filters_ShouldThrowForNullRegistry() => Assert.Throws<ArgumentNullException>
        (
            static () => _ = new RenderingOptions
            {
                Filters = null!
            }
        );

        [Test]
        public static void PrettyPrint_ShouldBeDisabledByDefault()
        {
            Assert.That(new RenderingOptions().PrettyPrint, Is.False);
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
        public static void WithFilter_ShouldAddFilterWithoutMutatingOriginalOptions()
        {
            RenderingOptions options = new();
            AsyncFilterDelegate filter = static (_, _) => new ValueTask<string>(string.Empty);

            RenderingOptions updatedOptions = options.WithFilter("markdown", filter);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(options.Filters, Is.Empty);
                    Assert.That(updatedOptions.Filters["markdown"], Is.SameAs(filter));
                }
            );
        }

        [Test]
        public static void WithFilter_ShouldRegisterCaseInsensitiveName()
        {
            AsyncFilterDelegate filter = static (_, _) => new ValueTask<string>(string.Empty);

            RenderingOptions options = new RenderingOptions().WithFilter("markdown", filter);

            Assert.That(options.Filters["MARKDOWN"], Is.SameAs(filter));
        }

        [Test]
        public static void WithFilter_ShouldCopyAssignedFilters()
        {
            AsyncFilterDelegate filter = static (_, _) => new ValueTask<string>(string.Empty);
            Dictionary<string, AsyncFilterDelegate> filters = new(StringComparer.Ordinal) { ["markdown"] = filter };
            RenderingOptions options = new() { Filters = filters };

            RenderingOptions updated = options.WithFilter("custom", filter);
            filters.Clear();

            Assert.That(updated.Filters["MARKDOWN"], Is.SameAs(filter));
        }

        [Test]
        public static void WithFilter_ShouldRejectConflictingNamesInAssignedRegistry()
        {
            AsyncFilterDelegate filter = static (_, _) => new ValueTask<string>("first");
            Dictionary<string, AsyncFilterDelegate> filters = new(StringComparer.Ordinal)
            {
                ["markdown"] = filter,
                ["MARKDOWN"] = static (_, _) => new ValueTask<string>("second")
            };
            RenderingOptions options = new() { Filters = filters };

            Assert.Throws<ArgumentException>(() => options.WithFilter("custom", filter));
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
    }
}
