/********************************************************************************
* PugTestData.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

#pragma warning disable CA1515 // Generated assemblies reference these public fixture data contracts.

namespace Pug.Tests
{
    public sealed class PugTestData
    {
        public Dictionary<string, string> Attributes { get; init; } = new();

        public IReadOnlyList<string> Classes { get; init; } = Array.Empty<string>();

        public int Count { get; init; }

        public bool Disabled { get; init; }

        public IReadOnlyList<string> EmptyItems { get; init; } = Array.Empty<string>();

        public bool Enabled { get; init; }

        public IReadOnlyList<PugTestGroup> Groups { get; init; } = Array.Empty<PugTestGroup>();

        public IReadOnlyList<string> Items { get; init; } = Array.Empty<string>();

        public string Name { get; init; } = string.Empty;

        public bool Nested { get; init; }

        public int NumericChoice { get; init; }

        public bool Primary { get; init; }

        public bool Secondary { get; init; }

        public string StringChoice { get; init; } = string.Empty;

        public string TrustedAttribute { get; init; } = string.Empty;

        public string TrustedHtml { get; init; } = string.Empty;

        public string UnsafeText { get; init; } = string.Empty;
    }

    public sealed class PugTestGroup
    {
        public IReadOnlyList<string> Items { get; init; } = Array.Empty<string>();

        public string Name { get; init; } = string.Empty;
    }
}
