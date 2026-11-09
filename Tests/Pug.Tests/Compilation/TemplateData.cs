/********************************************************************************
* TemplateData.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections;
using System.Collections.Generic;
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
}
