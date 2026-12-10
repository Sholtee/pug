/********************************************************************************
* JsonScalarConversionBenchmarks.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    [MemoryDiagnoser]
    [WarmupCount(3)]
    [IterationCount(3)]
    public class JsonScalarConversionBenchmarks
    {
        private readonly dynamic _raw = 42L;
        private dynamic _scalar = null!;

        [GlobalSetup]
        public void Setup()
        {
            JsonModel model = new("{\"value\":42}");
            _scalar = model.JsonData.value;
        }

        [Benchmark(Baseline = true)]
        public int ClrScalarCast() => (int) _raw;

        [Benchmark]
        public int JsonScalarAssignment() => _scalar;

        [Benchmark]
        public int JsonScalarCast() => (int) _scalar;
    }
}
