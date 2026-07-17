/********************************************************************************
* ExpressionReaderBenchmarks.cs                                                 *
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
    public class ExpressionReaderBenchmarks
    {
        [Params("model.IsVisible", "model.Items[GetIndex(\"featured\")].Any(item => item.IsVisible)")]
        public string Expression { get; set; } = null!;

        [Benchmark]
        public string ReadExpression()
        {
            SourceReader source = new(new StringReader(Expression));

            return ExpressionReader.Read(source, out _);
        }

        private abstract record ExpressionReader : ExpressionToken
        {
            public static string Read(SourceReader source, out int tokenEnd) =>
                ReadExpression(source, 0, out tokenEnd, consumeFullText: true);
        }
    }
}
