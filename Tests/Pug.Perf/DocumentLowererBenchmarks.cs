/********************************************************************************
* DocumentLowererBenchmarks.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;

using BenchmarkDotNet.Attributes;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Perf
{
    using CodeAnalysis;
    using ASTLowerer;
    using Compilation;
    using Composition;
    using Parser;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class DocumentLowererBenchmarks
    {
        private readonly TemplateCompositionContext _compositionContext = new(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest);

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

            DiagnosticBag diagnostics = new();
            ComposedTemplate composition = TemplateComposer.Compose
            (
                _compositionContext,
                new CompositionRequest
                (
                    new TemplateReference(null),
                    diagnostics
                )
                {
                    SourceReader = source
                }
            );
            if (!Parser.TryParse(composition, diagnostics, out Document? document))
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
        public object Lower() => DocumentLowerer.Default.Lower(_document, _request);
    }
}
