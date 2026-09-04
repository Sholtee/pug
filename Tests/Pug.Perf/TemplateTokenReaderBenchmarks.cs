/********************************************************************************
* TemplateTokenReaderBenchmarks.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    using Composition;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateTokenReaderBenchmarks
    {
        #region Private
        private sealed class InMemorySourceFactory(params IEnumerable<string> resources)
        {
#pragma warning disable CA1859
            private readonly IReadOnlyDictionary<string, string> _resources = resources.ToDictionary(x => x, LoadSource, StringComparer.Ordinal);
#pragma warning restore CA1859

            private static string LoadSource(string fileName)
            {
                using Stream resource = typeof(TemplateTokenReaderBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{fileName}")!;
                using StreamReader reader = new(resource);

                return reader.ReadToEnd();
            }

            public StringReader Open(SourceDocument document) => new(_resources[document.Name]);
        }

        private InMemorySourceFactory _sourceFactory = null!;
        #endregion

        [GlobalSetup]
        public void Setup() => _sourceFactory = new InMemorySourceFactory
        (
            "Mixed.Child.pug",
            "Mixed.Entry.pug",
            "Mixed.Layout.pug"
        );

        [Benchmark]
        public int ReadMixedTemplate()
        {
            using TemplateTokenReader reader = new("Mixed.Entry.pug", _sourceFactory.Open);
            int tokenCount = 0;

            while (reader.MoveNext())
                tokenCount++;

            return tokenCount;
        }
    }
}
