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

        private static ValueTask<string> CData(string content, IReadOnlyDictionary<string, object?> _) => new($"<![CDATA[{content}]]>");

        private static ValueTask<string> Custom(string content, IReadOnlyDictionary<string, object?> arguments)
        {
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(arguments["opt"], Is.EqualTo("val"));
                    Assert.That(arguments["num"], Is.EqualTo(2));
                }
            );

            return new($"BEGIN{content}END");
        }

        private static string FormatArgumentValue(object? value) => value switch
        {
            null => "null",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };

        [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "The filter intentionally verifies lowercase output.")]
        private static ValueTask<string> Lowercase(string content, IReadOnlyDictionary<string, object?> _) => new(content.ToLowerInvariant());

        private static ValueTask<string> Repeat(string content, IReadOnlyDictionary<string, object?> arguments) => new
        (
            string.Concat(Enumerable.Repeat(content, Convert.ToInt32(arguments["count"], CultureInfo.InvariantCulture)))
        );

        private static ValueTask<string> RenderArguments(string _, IReadOnlyDictionary<string, object?> arguments) => new
        (
            string.Join
            (
                "|",
                arguments
                    .OrderBy(static argument => argument.Key, StringComparer.Ordinal)
                    .Select
                    (
                        static argument => $"{argument.Key}:{argument.Value?.GetType().Name ?? "null"}={FormatArgumentValue(argument.Value)}"
                    )
            )
        );

        private static TOptions RegisterFilters<TOptions>(TOptions options) where TOptions : RenderingOptions =>
            s_filters.Aggregate(options, static (current, filter) => current.WithFilter(filter.Key, filter.Value));

        private static ValueTask<string> Uppercase(string content, IReadOnlyDictionary<string, object?> _) => new(content.ToUpperInvariant());

        private static ValueTask<string> Verbatim(string content, IReadOnlyDictionary<string, object?> _) => new(content);

        private static async ValueTask<string> UppercaseAsync(string content, IReadOnlyDictionary<string, object?> _)
        {
            await Task.Yield();
            return content.ToUpperInvariant();
        }

        private static ValueTask<string> Wrap(string content, IReadOnlyDictionary<string, object?> arguments)
        {
            string tag = (string) arguments["tag"]!;
            return new ValueTask<string>($"<{tag}>{content}</{tag}>");
        }
    }
}
