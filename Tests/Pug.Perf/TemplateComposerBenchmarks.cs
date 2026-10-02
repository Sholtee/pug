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
    public class TemplateTokenizationCacheBenchmarks
    {
        #region Private
        private SourceDocument[] _documents = null!;

        private Dictionary<string, string> _sources = null!;

        private int Compose(SourceDocument document, TemplateTokenizationCache cache) => TemplateComposer.Compose
        (
            document,
            cache,
            Open,
            static _ => { },
            default
        ).Tokens.Count;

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
        public int IsolatedTokenization()
        {
            int tokenCount = 0;

            foreach (SourceDocument document in _documents)
                tokenCount += Compose(document, new TemplateTokenizationCache());

            return tokenCount;
        }

        [Benchmark]
        public int SharedTokenization()
        {
            TemplateTokenizationCache cache = new();
            int tokenCount = 0;

            foreach (SourceDocument document in _documents)
                tokenCount += Compose(document, cache);

            return tokenCount;
        }
    }
}
