/********************************************************************************
* TemplateData.cs                                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

#pragma warning disable CA1515 // Generated assemblies reference these public fixture data contracts.

namespace Pug.Compilation.Tests
{
    public sealed class Product
    {
        public Product(string name, int stock, IReadOnlyList<string> tags)
        {
            Name = name;
            Stock = stock;
            Tags = tags;
        }

        public string Name { get; }

        public int Stock { get; }

        public IReadOnlyList<string> Tags { get; }
    }

    public sealed class TemplateData
    {
        internal static string InternalTitle => "Internal";

        public string Title { get; } = string.Empty;

        public IReadOnlyList<Product> Products { get; } = System.Array.Empty<Product>();

        public IDictionary Attributes { get; } = new Dictionary<string, object?>();

        public bool IsAuthenticated { get; }

        public bool IsAdmin { get; }

        public string ElementName { get; } = "aside";

        public string TrustedHtml { get; } = string.Empty;

        public Task<string> Body { get; } = Task.FromResult(string.Empty);
    }

    public class BasePropertyModel
    {
        public string Title { get; } = "base title";

        public string Subtitle { get; } = "base subtitle";

        public string Caption { get; } = "base caption";
    }

    public sealed class DerivedPropertyModel : BasePropertyModel
    {
        [SuppressMessage("Design", "CA1051:Do not declare visible instance fields", Justification = "A public field must hide the base property during normal member lookup.")]
        public new readonly string Title = "field";

        [SuppressMessage("Design", "CA1044:Properties should not be write only", Justification = "The test needs a public property with a private getter that hides a readable base property.")]
        public new string Subtitle { private get; set; } = "private";

        public new string Caption { get; } = "derived caption";
    }

    public interface IDynamicTemplateData
    {
        dynamic Data { get; }

        object StaticData { get; }

        IReadOnlyList<dynamic> Items { get; }
    }
}
