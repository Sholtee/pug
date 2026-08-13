/********************************************************************************
* ExpressionReaderBenchmarks.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;

using BenchmarkDotNet.Attributes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Perf
{
    using Internals;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class ExpressionReaderBenchmarks : IDisposable
    {
        private SourceReader _source = null!;

        private abstract record ExpressionReader : ExpressionToken
        {
            public static ExpressionSyntax Read(SourceReader source, out int tokenEnd) =>
                ReadExpression(source, 0, consumeFullText: true, out tokenEnd);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
                _source.Dispose();
        }

        [Params("model.IsVisible", "model.Items[GetIndex(\"featured\")].Any(item => item.IsVisible)")]
        public string Expression { get; set; } = null!;

        [GlobalSetup]
        public void Setup() => _source = new(new StringReader(Expression));

        [Benchmark]
        public ExpressionSyntax ReadExpression() => ExpressionReader.Read(_source, out _);

        [GlobalCleanup]
        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
