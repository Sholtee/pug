/********************************************************************************
* TemplateData.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;

#pragma warning disable CA1515 // Generated assemblies reference these public fixture data contracts.

namespace Pug.ASTLowerer.Tests
{
    public sealed class Product(string name, int stock, IReadOnlyList<string> tags)
    {
        public string Name { get; } = name;

        public int Stock { get; } = stock;

        public IReadOnlyList<string> Tags { get; } = tags;
    }

    public sealed class TemplateData
    {
        public string Title { get; } = string.Empty;

        public IReadOnlyList<Product> Products { get; } = [];

        public IDictionary Attributes { get; } = new Dictionary<string, object?>();

        public bool IsAuthenticated { get; }

        public bool IsAdmin { get; }

        public string ElementName { get; } = "aside";

        public string TrustedHtml { get; } = string.Empty;

        public Task<string> Body { get; } = Task.FromResult(string.Empty);
    }
}
