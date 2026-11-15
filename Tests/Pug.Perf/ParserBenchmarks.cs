/********************************************************************************
* ParserBenchmarks.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.IO;

using BenchmarkDotNet.Attributes;
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Perf
{
    using CodeAnalysis;
    using Compilation;
    using Composition;
    using Parser;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class ParserBenchmarks
    {
        private readonly TemplateCompositionContext _compositionContext = new(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest);

        private string _source = null!;

        [Params("Small.pug", "Medium.pug", "Large.pug")]
        public string Input { get; set; } = null!;

        [GlobalSetup]
        public void Setup()
        {
            using Stream resource = typeof(ParserBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{Input}")!;
            using StreamReader reader = new(resource);

            _source = reader.ReadToEnd();
        }

        [Benchmark]
        public bool TryParse()
        {
            using StringReader source = new(_source);
            DiagnosticBag diagnostics = new();
            ComposedTemplate tokens = TemplateComposer.Compose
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

            return Parser.TryParse(tokens, diagnostics, out _);
        }
    }
}
