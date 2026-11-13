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
    using Lexer;

    [MemoryDiagnoser]
    [SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "BenchmarkDotNet requires public benchmark classes.")]
    public class ExpressionReaderBenchmarks : IDisposable
    {
        [SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Provides access to the protected expression reader without adding tokenization to the benchmark.")]
        private sealed record BenchmarkExpressionToken : ExpressionToken
        {
            public static ExpressionSyntax Read(LexerState state)
            {
                TryReadExpression(state, 0, consumeFullText: true, out CSharpSyntax<ExpressionSyntax>? expression, out _);
                return expression!.Syntax;
            }

            public override void WriteTo(ITextOutput output) => throw new NotSupportedException();
        }

        private SourceReader _source = null!;
        private LexerState _state = null!;

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
                _source.Dispose();
        }

        [Params("model.IsVisible", "model.Items[GetIndex(\"featured\")].Any(item => item.IsVisible)")]
        public string Expression { get; set; } = null!;

        [GlobalSetup]
        public void Setup()
        {
            _source = new(new StringReader(Expression));
            _state = new
            (
                _source,
                new DiagnosticBag(),
                new StringBuilderPool()
            );
        }

        [Benchmark]
        public ExpressionSyntax ReadExpression() => BenchmarkExpressionToken.Read(_state);

        [GlobalCleanup]
        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
