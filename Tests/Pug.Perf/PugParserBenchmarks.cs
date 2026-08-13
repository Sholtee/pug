/********************************************************************************
* PugParserBenchmarks.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.IO;

using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    using Internals;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class PugParserBenchmarks
    {
        private string _source = null!;

        [Params("Small.pug", "Medium.pug", "Large.pug")]
        public string Input { get; set; } = null!;

        [GlobalSetup]
        public void Setup()
        {
            using Stream resource = typeof(PugParserBenchmarks).Assembly.GetManifestResourceStream($"Pug.Perf.PugFiles.{Input}")!;
            using StreamReader reader = new(resource);

            _source = reader.ReadToEnd();
        }

        [Benchmark]
        public object Parse()
        {
            using StringReader source = new(_source);
            using TemplateTokenReader tokens = new(source);

            return new PugParser(tokens).Parse();
        }
    }
}
