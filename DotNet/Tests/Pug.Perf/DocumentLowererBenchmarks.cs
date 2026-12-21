/********************************************************************************
* DocumentLowererBenchmarks.cs                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;

using BenchmarkDotNet.Attributes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Perf
{
    using CodeAnalysis;
    using ASTLowerer;
    using Compilation;
    using Composition;
    using Parser;

    [MemoryDiagnoser]
    public class DocumentLowererBenchmarks
    {
        private readonly TemplateCompositionContext _compositionContext = new(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest);

        private readonly DiagnosticBag _diagnostics = [];

        private Document _document = null!;

        private LoweringRequest _request = null!;

        [Params("Small.pug", "Medium.pug", "Large.pug")]
        public string Input { get; set; } = null!;

        [Params(false, true)]
        public bool RequireSerializableOutput { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            using Stream resource = typeof(DocumentLowererBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{Input}")!;
            using StreamReader reader = new(resource);
            using StringReader source = new(reader.ReadToEnd());

            ComposedTemplate composition = TemplateComposer.Compose
            (
                _compositionContext,
                new CompositionRequest
                (
                    new TemplateReference(null),
                    _diagnostics
                )
                {
                    SourceReader = source
                }
            );
            if (!Parser.TryParse(composition, _diagnostics, out Document? document))
                throw new InvalidOperationException();

            _document = document;
            _request = LoweringRequest.CreateForRuntime
            (
                typeof(object),
                Input,
                new DependencyCollector
                (
                    new AssemblyReferenceProvider()
                ),
                RequireSerializableOutput
            );
        }

        [Benchmark]
        public object Lower() => DocumentLowerer.Default.TryLower(_document, _request, _diagnostics, null, out CompilationUnitSyntax? unit)
            ? unit
            : throw new InvalidOperationException();
    }
}
