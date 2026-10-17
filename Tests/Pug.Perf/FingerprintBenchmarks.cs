/********************************************************************************
* FingerprintBenchmarks.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;

using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    [MemoryDiagnoser]
    [WarmupCount(3)]
    [IterationCount(3)]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class FingerprintBenchmarks
    {
        private object?[] _components = null!;

        [Params("Empty", "TemplateIdentity", "EmptyComponents")]
        public string Scenario { get; set; } = null!;

        [GlobalSetup]
        public void Setup() => _components = Scenario switch
        {
            "Empty" => [],
            "TemplateIdentity" => ["/Views/Home/Index.pug", "global::Example.Models.HomeViewModel"],
            "EmptyComponents" => [null, string.Empty, null, string.Empty],
            _ => throw new NotSupportedException()
        };

        [Benchmark]
        public string Create() => Fingerprint.Create(_components);
    }
}
