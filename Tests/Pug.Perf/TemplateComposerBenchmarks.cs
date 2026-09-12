/********************************************************************************
* TemplateComposerBenchmarks.cs                                                 *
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
    public class TemplateComposerBenchmarks
    {
        #region Private
        private sealed class InMemorySourceFactory(params IEnumerable<string> resources)
        {
#pragma warning disable CA1859
            private readonly IReadOnlyDictionary<string, string> _resources = resources.ToDictionary(x => x, LoadSource, StringComparer.Ordinal);
#pragma warning restore CA1859

            private static string LoadSource(string fileName)
            {
                using Stream resource = typeof(TemplateComposerBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{fileName}")!;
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
        public int ReadMixedTemplate() => TemplateComposer.Compose("Mixed.Entry.pug", _sourceFactory.Open).Tokens.Count;
    }

    [MemoryDiagnoser]
    [ShortRunJob]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateComposerLargeTemplateBenchmarks
    {
        #region Private
        private static readonly string s_source = "using System.Text\n" + string.Concat(Enumerable.Repeat("p Content\n", 10_000));
        #endregion

        [Params(false, true)]
        public bool Included { get; set; }

        [Benchmark]
        public int ReadAllTokens()
        {
            using StringReader source = new(Included ? "include Child.pug" : s_source);
            return TemplateComposer.Compose
            (
                source,
                static _ => new StringReader(s_source),
                new SourceDocument("Entry.pug", Path.GetFullPath("Entry.pug"))
            ).Tokens.Count;
        }
    }
}
