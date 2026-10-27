/********************************************************************************
* ParserBenchmarks.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.IO;

using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    using Compilation;
    using Composition;
    using Parser;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class ParserBenchmarks
    {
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
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            DiagnosticBag diagnostics = [.. tokens.Diagnostics];

            return Parser.TryParse(tokens, diagnostics, out _);
        }
    }
}
