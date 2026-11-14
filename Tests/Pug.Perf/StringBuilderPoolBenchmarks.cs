/********************************************************************************
* StringBuilderPoolBenchmarks.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.Text;

using BenchmarkDotNet.Attributes;

namespace Pug.Perf
{
    using Lexer;

    [MemoryDiagnoser]
    [ShortRunJob]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class StringBuilderPoolBenchmarks
    {
        private readonly StringBuilderPool _pool = new();

        // Include empty-operation overhead and both sides of the default retention limit.
        [Params(0, 128, 4_096, 4_097)]
        public int ContentLength { get; set; }

        // Measure steady-state reuse; pool construction and initial growth are outside the timing.
        [GlobalSetup]
        public void Setup() => _ = ReuseBuilder();

        [Benchmark(Baseline = true)]
        public string AllocateBuilder()
        {
            StringBuilder builder = new();
            builder.Append('x', ContentLength);
            return builder.ToString();
        }

        [Benchmark]
        public string ReuseBuilder()
        {
            StringBuilder builder = _pool.Rent();
            try
            {
                builder.Append('x', ContentLength);
                return builder.ToString();
            }
            finally
            {
                _pool.Return(builder);
            }
        }
    }
}
