/********************************************************************************
* PugTests.Filters.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace Pug.Tests
{
    internal sealed partial class PugTests
    {
        private static readonly KeyValuePair<string, AsyncFilterDelegate>[] s_filters =
        [
            new("uppercase", Uppercase),
            new("lowercase", Lowercase),
            new("wrap", Wrap),
            new("repeat", Repeat),
            new("arguments", RenderArguments),
            new("async-uppercase", UppercaseAsync),
            new("cdata", CData),
            new("custom", Custom),
            new("verbatim", Verbatim)
        ];

        private static ValueTask<string> CData(FilterRequest request, CancellationToken cancellationToken) => new($"<![CDATA[{request.Content}]]>");

        private static ValueTask<string> Custom(FilterRequest request, CancellationToken cancellationToken)
        {
            Assert.That
            (
                request.Arguments,
                Is.EqualTo
                (
                    new KeyValuePair<string, object?>[]
                    {
                        new("opt", "val"),
                        new("num", 2)
                    }
                )
            );

            return new($"BEGIN{request.Content}END");
        }

        private static string FormatArgumentValue(object? value) => value switch
        {
            null => "null",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };

        [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "The filter intentionally verifies lowercase output.")]
        private static ValueTask<string> Lowercase(FilterRequest request, CancellationToken cancellationToken) => new(request.Content.ToLowerInvariant());

        private static ValueTask<string> Repeat(FilterRequest request, CancellationToken cancellationToken) => new
        (
            string.Concat
            (
                Enumerable.Repeat
                (
                    request.Content,
                    Convert.ToInt32
                    (
                        request.Arguments.Single(static argument => argument.Key == "count").Value,
                        CultureInfo.InvariantCulture
                    )
                )
            )
        );

        private static ValueTask<string> RenderArguments(FilterRequest request, CancellationToken cancellationToken) => new
        (
            string.Join
            (
                "|",
                request.Arguments
                    .Select
                    (
                        static argument => $"{argument.Key}:{argument.Value?.GetType().Name ?? "null"}={FormatArgumentValue(argument.Value)}"
                    )
            )
        );

        private static TOptions RegisterFilters<TOptions>(TOptions options) where TOptions : RenderingOptions =>
            s_filters.Aggregate(options, static (current, filter) => current.WithFilter(filter.Key, filter.Value));

        private static ValueTask<string> Uppercase(FilterRequest request, CancellationToken cancellationToken) => new(request.Content.ToUpperInvariant());

        private static ValueTask<string> Verbatim(FilterRequest request, CancellationToken cancellationToken) => new(request.Content);

        private static async ValueTask<string> UppercaseAsync(FilterRequest request, CancellationToken cancellationToken)
        {
            await Task.Yield();
            return request.Content.ToUpperInvariant();
        }

        private static ValueTask<string> Wrap(FilterRequest request, CancellationToken cancellationToken)
        {
            string tag = (string) request.Arguments
                .Single(static argument => argument.Key == "tag")
                .Value!;
            return new ValueTask<string>($"<{tag}>{request.Content}</{tag}>");
        }
    }
}
