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
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Perf
{
    using CodeAnalysis;
    using Composition;

    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public abstract class TemplateComposerBenchmarksBase
    {
        private readonly Func<SourceDocument, TextReader> _sourceFactory;

        private StringReader Open(SourceDocument document) => new(Sources[document.FilePath!]);

        protected TemplateComposerBenchmarksBase(Dictionary<string, string> sources)
        {
            Sources = sources.ToDictionary
            (
                source => Path.GetFullPath(source.Key),
                source => source.Value,
                Path.DirectorySeparatorChar is '\\' ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal
            );
            _sourceFactory = Open;
        }

        protected Dictionary<string, string> Sources { get; }

        private protected TemplateComposer CreateComposer() => new(_sourceFactory, CSharpParseOptions.Latest);

        protected int Compose(string filePath) => CreateComposer()
            .Compose
            (
                new CompositionRequest
                (
                    new TemplateReference
                    (
                        new SourceDocument
                        (
                            Path.GetFileName(filePath),
                            Path.GetFullPath(filePath)
                        )
                    ),
                    new DiagnosticBag()
                )
            )
            .Tokens!
            .Count;

        // Entry templates are always retokenized; only dependencies reuse cached tokens.
        private protected static int Compose(SourceDocument document, TemplateComposer composer) => composer
            .Compose
            (
                new CompositionRequest
                (
                    new TemplateReference(document),
                    new DiagnosticBag()
                )
            )
            .Tokens!
            .Count;
    }

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateComposerMixedTemplateBenchmarks() : TemplateComposerBenchmarksBase
    (
        new()
        {
            ["Mixed.Child.pug"] = "ul\n  li Included navigation item\n  li Another included item\n",
            ["Mixed.Entry.pug"] = "extends Mixed.Layout.pug\n\nblock content\n  article\n    h1 Mixed template benchmark\n    p This content overrides the root block.\n    include Mixed.Child.pug\n    footer Finished\n",
            ["Mixed.Layout.pug"] = "doctype html\nhtml\n  head\n    title Template token reader benchmark\n  body\n    main\n      block content\n        p Default content\n"
        }
    )
    {
        [Benchmark]
        public int ComposeMixedTemplate() => Compose("Mixed.Entry.pug");
    }

    [MemoryDiagnoser]
    [ShortRunJob]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateComposerSharedDependencyCacheBenchmarks() : TemplateComposerBenchmarksBase([])
    {
        private SourceDocument[] _documents = null!;

        [Params(4, 16)]
        public int TemplateCount { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            const string c_page = "extends Shared/Layout.pug\nblock content\n  main\n    include Shared/Card.pug\n    include Shared/Card.pug";

            string
                root = Path.GetFullPath(Path.Combine("BenchmarkTemplates", "TokenizationCache")),
                shared = Path.Combine(root, "Shared");

            Sources.Clear();
            Sources[Path.Combine(shared, "Badge.pug")] = "span.badge New";
            Sources[Path.Combine(shared, "Card.pug")] = "article.card\n  include Badge.pug";
            Sources[Path.Combine(shared, "Footer.pug")] = "footer Copyright";
            Sources[Path.Combine(shared, "Header.pug")] = "header\n  h1 Site";
            Sources[Path.Combine(shared, "Layout.pug")] = "doctype html\nhtml\n  body\n    include Header.pug\n    block content\n    include Footer.pug";

            _documents = new SourceDocument[TemplateCount];

            for (int index = 0; index < _documents.Length; index++)
            {
                string path = Path.Combine(root, $"Page{index}.pug");
                Sources.Add(path, c_page);
                _documents[index] = new SourceDocument(Path.GetFileName(path), path);
            }
        }

        [Benchmark(Baseline = true)]
        public int PerTemplateCache()
        {
            int tokenCount = 0;

            foreach (SourceDocument document in _documents)
                tokenCount += Compose
                (
                    document,
                    CreateComposer()
                );

            return tokenCount;
        }

        [Benchmark]
        public int SharedCache()
        {
            TemplateComposer composer = CreateComposer();
            int tokenCount = 0;

            foreach (SourceDocument document in _documents)
                tokenCount += Compose(document, composer);

            return tokenCount;
        }
    }

    [MemoryDiagnoser]
    [WarmupCount(3)]
    [IterationCount(3)]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateComposerLiteralFragmentCacheBenchmarks() : TemplateComposerBenchmarksBase
    (
        new()
        {
            ["Entry.pug"] = "include Child.pug\ninclude Child.pug",
            ["Child.pug"] = "include:raw payload.txt",
            ["Leaf.pug"] = "include:raw payload.txt",
            ["payload.txt"] = new('x', 4096)
        }
    )
    {
        private readonly SourceDocument _entry = new("Entry.pug")
        {
            FilePath = Path.GetFullPath("Entry.pug")
        };

        private TemplateComposer _composer = null!;

        [Params(false, true)]
        public bool Transitive { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            Sources[Path.GetFullPath("Child.pug")] = Transitive ? "include Leaf.pug" : "include:raw payload.txt";
            _composer = CreateComposer();
            _ = Compose(_entry, _composer);
        }

        [Benchmark(Baseline = true)]
        public int ColdCache() => Compose
        (
            _entry,
            CreateComposer()
        );

        [Benchmark]
        public int WarmCache() => Compose(_entry, _composer);
    }

    [MemoryDiagnoser]
    [ShortRunJob]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class TemplateComposerIncludeSlotsBenchmarks() : TemplateComposerBenchmarksBase
    (
        new()
        {
            ["Layout.pug"] = "main\n  block content\n    p Default",
            ["Card.pug"] = "article\n  p Card"
        }
    )
    {
        private readonly SourceDocument
            _plain = new("Plain.pug", Path.GetFullPath("Plain.pug")),
            _inherited = new("Inherited.pug", Path.GetFullPath("Inherited.pug"));

        private TemplateComposer _composer = null!;

        [Params(1, 32)]
        public int IncludeCount { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            string includes = string.Join("\n", Enumerable.Repeat("  include Card.pug", IncludeCount));

            Sources[_plain.FilePath!] = $"main\n{includes}";
            Sources[_inherited.FilePath!] = $"extends Layout.pug\nblock content\n{includes}";

            _composer = CreateComposer();
            _ = Compose(_plain, _composer);
            _ = Compose(_inherited, _composer);
        }

        [Benchmark(Baseline = true)]
        public int PlainTemplate() => Compose(_plain, _composer);

        [Benchmark]
        public int InheritedTemplate() => Compose(_inherited, _composer);
    }
}
