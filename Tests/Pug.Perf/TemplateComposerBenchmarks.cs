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
    public class TemplateComposerMixedTemplateBenchmarks
    {
        #region Private
        private sealed class InMemorySourceFactory(params IEnumerable<string> resources)
        {
#pragma warning disable CA1859
            private readonly IReadOnlyDictionary<string, string> _resources = resources.ToDictionary(x => x, LoadSource, StringComparer.Ordinal);
#pragma warning restore CA1859

            private static string LoadSource(string fileName)
            {
                using Stream resource = typeof(TemplateComposerMixedTemplateBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{fileName}")!;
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
        public int ComposeMixedTemplate() => TemplateComposer.Compose("Mixed.Entry.pug", _sourceFactory.Open).Template.Tokens.Count;
    }

    [MemoryDiagnoser]
    [ShortRunJob]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateComposerSharedDependencyCacheBenchmarks
    {
        #region Private
        private SourceDocument[] _documents = null!;

        private Dictionary<string, string> _sources = null!;

        private int Compose(SourceDocument document, TemplateCompositionCache cache) => TemplateComposer.Compose(document, cache, Open, default).Template.Tokens.Count;

        private StringReader Open(SourceDocument document) => new(_sources[document.FilePath!]);
        #endregion

        [Params(4, 16)]
        public int TemplateCount { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            const string c_page = "extends Shared/Layout.pug\nblock content\n  main\n    include Shared/Card.pug\n    include Shared/Card.pug";

            string
                root = Path.GetFullPath(Path.Combine("BenchmarkTemplates", "TokenizationCache")),
                shared = Path.Combine(root, "Shared");

            Dictionary<string, string> sources = new(Path.DirectorySeparatorChar is '\\' ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            {
                [Path.Combine(shared, "Badge.pug")] = "span.badge New",
                [Path.Combine(shared, "Card.pug")] = "article.card\n  include Badge.pug",
                [Path.Combine(shared, "Footer.pug")] = "footer Copyright",
                [Path.Combine(shared, "Header.pug")] = "header\n  h1 Site",
                [Path.Combine(shared, "Layout.pug")] = "doctype html\nhtml\n  body\n    include Header.pug\n    block content\n    include Footer.pug"
            };

            _documents = new SourceDocument[TemplateCount];

            for (int index = 0; index < _documents.Length; index++)
            {
                string path = Path.Combine(root, $"Page{index}.pug");
                sources.Add(path, c_page);
                _documents[index] = new SourceDocument(Path.GetFileName(path), path);
            }

            _sources = sources;
        }

        [Benchmark(Baseline = true)]
        public int PerTemplateCache()
        {
            int tokenCount = 0;

            foreach (SourceDocument document in _documents)
                tokenCount += Compose(document, new TemplateCompositionCache());

            return tokenCount;
        }

        [Benchmark]
        public int SharedCache()
        {
            TemplateCompositionCache cache = new();
            int tokenCount = 0;

            foreach (SourceDocument document in _documents)
                tokenCount += Compose(document, cache);

            return tokenCount;
        }
    }

    [MemoryDiagnoser]
    [WarmupCount(3)]
    [IterationCount(3)]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateComposerLiteralFragmentCacheBenchmarks
    {
        #region Private
        private readonly SourceDocument _entry = new("Entry.pug")
        {
            FilePath = Path.GetFullPath("Entry.pug")
        };

        private readonly string _payload = new('x', 4096);
        private TemplateCompositionCache _cache = null!;
        private Func<SourceDocument, TextReader> _sourceFactory = null!;

        private int Compose(TemplateCompositionCache cache)
        {
            using StringReader reader = new("include Child.pug\ninclude Child.pug");
            return TemplateComposer.Compose(reader, cache, _sourceFactory, _entry, default).Template.Tokens.Count;
        }
        #endregion

        [Params(false, true)]
        public bool Transitive { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            _cache = new TemplateCompositionCache();
            _sourceFactory = document => new StringReader(Path.GetFileName(document.FilePath!) switch
            {
                "Child.pug" => Transitive ? "include Leaf.pug" : "include:raw payload.txt",
                "Leaf.pug" => "include:raw payload.txt",
                "payload.txt" => _payload,
                _ => throw new InvalidOperationException()
            });
            _ = Compose(_cache);
        }

        [Benchmark(Baseline = true)]
        public int ColdCache() => Compose(new TemplateCompositionCache());

        [Benchmark]
        public int WarmCache() => Compose(_cache);
    }
}
